using System.Text.Json;
using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using soft.square.net.WebApi.Data.Messaging;
using ModularBlazor.Module.ERP.Expenses.Core.CategoryAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.ClaimAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.PettyCashAggregate;
using ModularBlazor.Module.ERP.Expenses.Infrastructure.Data;
using ModularBlazor.Module.ERP.Expenses.UseCases;
using ModularBlazor.Module.ERP.Expenses.UseCases.Claims;
using ModularBlazor.Module.ERP.Expenses.UseCases.Companies;
using ModularBlazor.Module.ERP.Expenses.UseCases.Ledger;

namespace ModularBlazor.Module.ERP.Expenses.IntegrationTests.Data;

/// <summary>Sending a claim and its payment to Finance, and Finance's answers, on a real PostgreSQL with the platform's real outbox.</summary>
public sealed class LedgerTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2027, 3, 15, 9, 0, 0, TimeSpan.Zero);
    }

    private sealed class Access(string? user) : IAccessScopes
    {
        public string? UserId => user;
        public Task<bool> HasPermissionAsync(string permission, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> HasPermissionAsync(string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
        public Task<IReadOnlyList<string>> ScopesAsync(string permission, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<string>>([]);
        public Task<IReadOnlyCollection<string>> PermissionsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyCollection<string>>([]);
        public Task<bool> UserHasPermissionAsync(string userId, string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
    }

    private static EfRepository<T> Repo<T>(ExpensesDbContext c) where T : class, IAggregateRoot => new(c);

    private static IntegrationEvents<ExpensesDbContext> EventsOf(ExpensesDbContext context) =>
        new(context, new IntegrationEventContext(), new IntegrationEventsSettings<ExpensesDbContext>(new IntegrationEventsOptions { Source = "erp-expenses" }));

    /// <summary>A company with an employee, a travel category (VAT reclaimed), and one approved claim of 114 (14 VAT).</summary>
    private static async Task<(ExpensesDbContext Context, ClaimDto Claim)> ApprovedAsync(PostgreSqlDatabase database, string tenant)
    {
        var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        context.Add(EmployeeCopy.Create("HQ", "E-001", "Sara Ali", "سارة علي", "active", null, 1));
        context.Add(ExpenseCategory.Create("HQ", "TRAVEL", new("Travel", "سفر", false, true)));
        await context.SaveChangesAsync(Ct);
        var directory = new CompanyDirectory(Repo<CompanyCopy>(context), new NoCompanies());
        var created = (await new CreateClaimHandler(Repo<ExpenseClaim>(context), Repo<ExpenseCategory>(context), Repo<EmployeeCopy>(context), directory, new Access("ann"), new Clock())
            .Handle(new CreateClaimCommand("HQ", "E-001", new ClaimInput("Cairo trip", [new ClaimLineInput(new DateOnly(2027, 3, 10), "TRAVEL", "Taxi", 114m, 14m, null, null)])), Ct)).Value;
        MoveClaimHandler Move(string user) => new(Repo<ExpenseClaim>(context), Repo<EmployeeCopy>(context), new Access(user), new Clock());
        var submitted = (await Move("ann").Handle(new MoveClaimCommand("HQ", created.Id, created.Version, ClaimStep.Submit), Ct)).Value;
        var approved = (await Move("bob").Handle(new MoveClaimCommand("HQ", created.Id, submitted.Version, ClaimStep.Approve), Ct)).Value;
        return (context, approved);
    }

    private static PostClaimHandler Poster(ExpensesDbContext c) => new(Repo<ExpenseClaim>(c), Repo<ExpenseCategory>(c), Repo<EmployeeCopy>(c), new Access("carl"), EventsOf(c));

    private static PayClaimHandler Payer(ExpensesDbContext c) => new(Repo<ExpenseClaim>(c), Repo<EmployeeCopy>(c), new Access("carl"), EventsOf(c), new Clock());

    private static IntegrationEnvelope Envelope(string type, object body) =>
        new(Guid.NewGuid(), type, "t", "entry", DateTimeOffset.UnixEpoch, "test", "erp-finance", JsonSerializer.SerializeToElement(body, body.GetType(), IntegrationEnvelope.JsonOptions));

    private static async Task AnswerAsync(ExpensesDbContext context, string documentType, int version, string? booked, string? refusal = null, string module = "erp-expenses")
    {
        var claim = await context.Claims.AsNoTracking().SingleAsync(Ct);
        var document = new DocumentRef(module, documentType, $"HQ:{claim.Id}", version);
        if (booked is not null)
            await new EntryPostedHandler(Repo<ExpenseClaim>(context), Repo<PettyCashFloat>(context), Repo<ExpenseCategory>(context), EventsOf(context)).HandleAsync(Envelope(ExpensesEvents.EntryPosted, new EntryPosted(document, "HQ", booked, new DateOnly(2027, 3, 15))), Ct);
        else
            await new PostingRejectedHandler(Repo<ExpenseClaim>(context), Repo<PettyCashFloat>(context)).HandleAsync(Envelope(ExpensesEvents.PostingRejected, new PostingRejected(document, "HQ", "no-rule", refusal!)), Ct);
        await context.SaveChangesAsync(Ct);
    }

    private static async Task<List<PostingRequested>> SentSinceAsync(ExpensesDbContext context, List<Guid> before)
    {
        context.ChangeTracker.Clear();
        var rows = await context.Set<OutboxMessage>().Where(m => !before.Contains(m.Id)).ToListAsync(Ct);
        return [.. rows.Select(m => JsonSerializer.Deserialize<IntegrationEnvelope>(m.Envelope, IntegrationEnvelope.JsonOptions)!.DataAs<PostingRequested>())];
    }

    private static Task<List<Guid>> OutboxAsync(ExpensesDbContext context) => context.Set<OutboxMessage>().Select(m => m.Id).ToListAsync(Ct);

    [Fact]
    public async Task SendingAnApprovedClaimWritesOneRequestWithTheRolesAndAFinanceAnswerBooksIt()
    {
        var (context, claim) = await ApprovedAsync(database, "ledger1");
        await using var _ = context;
        var before = await OutboxAsync(context);

        var sent = (await Poster(context).Handle(new PostClaimCommand("HQ", claim.Id, claim.Version), Ct)).Value;
        var twice = await Poster(context).Handle(new PostClaimCommand("HQ", claim.Id, sent.Version), Ct);

        (sent.Status, sent.LedgerStatus).ShouldBe(("approved", "pending"));
        twice.Status.ShouldBe(ResultStatus.Conflict);
        var requests = await SentSinceAsync(context, before);
        var request = requests.ShouldHaveSingleItem();
        (request.Document.SourceModule, request.Document.DocumentType, request.Document.DocumentId, request.Document.Version).ShouldBe(("erp-expenses", "expense-claim", $"HQ:{claim.Id}", 1));
        (request.Date, request.Currency).ShouldBe((new DateOnly(2027, 3, 15), "EGP"));
        request.Lines.Select(l => (l.Role, l.Amount)).ToArray().ShouldBe([("expense-travel", 100m), ("input-vat", 14m), ("employee-payable", 114m)]);

        await AnswerAsync(context, "expense-claim", 1, "JE-5");
        var booked = (await new GetClaimHandler(Repo<ExpenseClaim>(context), Repo<EmployeeCopy>(context), new Access("carl")).Handle(new GetClaimQuery("HQ", claim.Id), Ct)).Value;
        (booked.Status, booked.LedgerStatus, booked.LedgerEntry).ShouldBe(("posted", "posted", "JE-5"));
    }

    [Fact]
    public async Task AClaimThatIsNotApprovedIsNotSent()
    {
        await using var context = database.For("ledger2");
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        context.Add(EmployeeCopy.Create("HQ", "E-001", "Sara Ali", "سارة علي", "active", null, 1));
        context.Add(ExpenseCategory.Create("HQ", "TRAVEL", new("Travel", "سفر", false, true)));
        await context.SaveChangesAsync(Ct);
        var draft = (await new CreateClaimHandler(Repo<ExpenseClaim>(context), Repo<ExpenseCategory>(context), Repo<EmployeeCopy>(context),
            new CompanyDirectory(Repo<CompanyCopy>(context), new NoCompanies()), new Access("ann"), new Clock())
            .Handle(new CreateClaimCommand("HQ", "E-001", new ClaimInput("Trip", [])), Ct)).Value;
        var before = await OutboxAsync(context);

        var result = await Poster(context).Handle(new PostClaimCommand("HQ", draft.Id, draft.Version), Ct);

        result.Status.ShouldBe(ResultStatus.Conflict);
        (await SentSinceAsync(context, before)).ShouldBeEmpty();
    }

    [Fact]
    public async Task ARefusalShowsWhyAndTheClaimIsSentAgainWithTheNextVersion()
    {
        var (context, claim) = await ApprovedAsync(database, "ledger3");
        await using var _ = context;
        var sent = (await Poster(context).Handle(new PostClaimCommand("HQ", claim.Id, claim.Version), Ct)).Value;
        await AnswerAsync(context, "expense-claim", 1, null, "No posting rule for employee-payable");
        var refused = (await new GetClaimHandler(Repo<ExpenseClaim>(context), Repo<EmployeeCopy>(context), new Access("carl")).Handle(new GetClaimQuery("HQ", claim.Id), Ct)).Value;
        var before = await OutboxAsync(context);

        var again = (await Poster(context).Handle(new PostClaimCommand("HQ", claim.Id, refused.Version), Ct)).Value;
        await AnswerAsync(context, "expense-claim", 1, "JE-LATE");   // an answer to the first send: ignored
        var stale = (await new GetClaimHandler(Repo<ExpenseClaim>(context), Repo<EmployeeCopy>(context), new Access("carl")).Handle(new GetClaimQuery("HQ", claim.Id), Ct)).Value;

        (refused.LedgerStatus, refused.LedgerCode, refused.LedgerReason).ShouldBe(("rejected", "no-rule", "No posting rule for employee-payable"));
        again.LedgerStatus.ShouldBe("pending");
        (await SentSinceAsync(context, before)).ShouldHaveSingleItem().Document.Version.ShouldBe(2);
        (stale.LedgerStatus, stale.LedgerEntry).ShouldBe(("pending", null));
        sent.LedgerStatus.ShouldBe("pending");
    }

    [Fact]
    public async Task AnotherModulesAnswerIsIgnored()
    {
        var (context, claim) = await ApprovedAsync(database, "ledger4");
        await using var _ = context;
        await Poster(context).Handle(new PostClaimCommand("HQ", claim.Id, claim.Version), Ct);

        await AnswerAsync(context, "expense-claim", 1, "JE-X", module: "erp-payroll");

        (await context.Claims.AsNoTracking().SingleAsync(Ct)).LedgerStatus.ShouldBe(LedgerStatus.Pending);
    }

    [Fact]
    public async Task APaymentNeedsABookedClaimThenIsSentWithItsRolesAndBooked()
    {
        var (context, claim) = await ApprovedAsync(database, "ledger5");
        await using var _ = context;
        var early = await Payer(context).Handle(new PayClaimCommand("HQ", claim.Id, claim.Version, new DateOnly(2027, 3, 15), "bank", null), Ct);
        var sent = (await Poster(context).Handle(new PostClaimCommand("HQ", claim.Id, claim.Version), Ct)).Value;
        await AnswerAsync(context, "expense-claim", 1, "JE-5");
        var booked = (await new GetClaimHandler(Repo<ExpenseClaim>(context), Repo<EmployeeCopy>(context), new Access("carl")).Handle(new GetClaimQuery("HQ", claim.Id), Ct)).Value;
        var before = await OutboxAsync(context);

        var paying = (await Payer(context).Handle(new PayClaimCommand("HQ", claim.Id, booked.Version, new DateOnly(2027, 3, 15), "bank", "T-55"), Ct)).Value;
        var twice = await Payer(context).Handle(new PayClaimCommand("HQ", claim.Id, paying.Version, new DateOnly(2027, 3, 15), "bank", "T-55"), Ct);
        await AnswerAsync(context, "expense-payment", 1, "JE-6");
        var paid = (await new GetClaimHandler(Repo<ExpenseClaim>(context), Repo<EmployeeCopy>(context), new Access("carl")).Handle(new GetClaimQuery("HQ", claim.Id), Ct)).Value;

        early.Status.ShouldBe(ResultStatus.Conflict);
        (paying.PaymentStatus, paying.PaidFrom, paying.PaymentReference, paying.PaidBy).ShouldBe(("pending", "bank", "T-55", "carl"));
        twice.Status.ShouldBe(ResultStatus.Conflict);
        var request = (await SentSinceAsync(context, before)).ShouldHaveSingleItem();
        (request.Document.DocumentType, request.Date).ShouldBe(("expense-payment", new DateOnly(2027, 3, 15)));
        request.Lines.Select(l => (l.Role, l.Amount)).ToArray().ShouldBe([("employee-payable", 114m), ("payment-bank", 114m)]);
        (paid.Status, paid.PaymentStatus, paid.PaymentEntry, paid.LedgerEntry).ShouldBe(("paid", "posted", "JE-6", "JE-5"));
        sent.LedgerStatus.ShouldBe("pending");
    }

    [Fact]
    public async Task TheListFiltersByPhase()
    {
        var (context, claim) = await ApprovedAsync(database, "ledger6");
        await using var _ = context;
        ListClaimsHandler Handler() => new(Repo<ExpenseClaim>(context), Repo<EmployeeCopy>(context), new CompanyDirectory(Repo<CompanyCopy>(context), new NoCompanies()), new Access("carl"));
        async Task<int> CountAsync(string phase) => (await Handler().Handle(new ListClaimsQuery("HQ", phase, null, false, 0, 50), Ct)).Value.Total;

        (await CountAsync("approved")).ShouldBe(1);
        (await CountAsync("posted")).ShouldBe(0);
        await Poster(context).Handle(new PostClaimCommand("HQ", claim.Id, claim.Version), Ct);
        await AnswerAsync(context, "expense-claim", 1, "JE-5");
        (await CountAsync("approved")).ShouldBe(0);
        (await CountAsync("posted")).ShouldBe(1);
        (await CountAsync("paid")).ShouldBe(0);
        (await Should.ThrowAsync<DomainException>(() => CountAsync("later"))).Message.ShouldContain("posted or paid");
    }
}
