using System.Text.Json;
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
using ModularBlazor.Module.ERP.Expenses.UseCases.Reports;

namespace ModularBlazor.Module.ERP.Expenses.IntegrationTests.Data;

/// <summary>The reports and the claim-posted event, on a real PostgreSQL with the platform's real outbox.</summary>
public sealed class ReportTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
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

    private static CompanyDirectory Companies(ExpensesDbContext c) => new(Repo<CompanyCopy>(c), new NoCompanies());

    /// <summary>One company with two approved claims (100 + 40 travel and 60 meals) of the same employee.</summary>
    private static async Task<(ExpensesDbContext Context, List<ClaimDto> Claims)> TwoApprovedAsync(PostgreSqlDatabase database, string tenant)
    {
        var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        context.Add(EmployeeCopy.Create("HQ", "E-001", "Sara Ali", "سارة علي", "active", null, 1));
        context.Add(ExpenseCategory.Create("HQ", "TRAVEL", new("Travel", "سفر", false, true)));
        context.Add(ExpenseCategory.Create("HQ", "MEALS", new("Meals", "وجبات", false, false)));
        await context.SaveChangesAsync(Ct);
        var claims = new List<ClaimDto>();
        foreach (var lines in new[] { new[] { ("TRAVEL", 100m), ("MEALS", 60m) }, new[] { ("TRAVEL", 40m) } })
        {
            var created = (await new CreateClaimHandler(Repo<ExpenseClaim>(context), Repo<ExpenseCategory>(context), Repo<EmployeeCopy>(context), Companies(context), new Access("ann"), new Clock())
                .Handle(new CreateClaimCommand("HQ", "E-001", new ClaimInput("Trip", [.. lines.Select(l => new ClaimLineInput(new DateOnly(2027, 3, 10), l.Item1, "x", l.Item2, 0m, null, null))])), Ct)).Value;
            MoveClaimHandler Move(string user) => new(Repo<ExpenseClaim>(context), Repo<EmployeeCopy>(context), new Access(user), new Clock());
            var submitted = (await Move("ann").Handle(new MoveClaimCommand("HQ", created.Id, created.Version, ClaimStep.Submit), Ct)).Value;
            claims.Add((await Move("bob").Handle(new MoveClaimCommand("HQ", created.Id, submitted.Version, ClaimStep.Approve), Ct)).Value);
        }
        return (context, claims);
    }

    private static IntegrationEnvelope Envelope(object body) =>
        new(Guid.NewGuid(), ExpensesEvents.EntryPosted, "t", "entry", DateTimeOffset.UnixEpoch, "test", "erp-finance", JsonSerializer.SerializeToElement(body, body.GetType(), IntegrationEnvelope.JsonOptions));

    private static async Task<List<ClaimPosted>> PostedSinceAsync(ExpensesDbContext context, List<Guid> before)
    {
        context.ChangeTracker.Clear();
        var rows = await context.Set<OutboxMessage>().Where(m => !before.Contains(m.Id) && m.Type == ExpensesEvents.ClaimPosted).ToListAsync(Ct);
        return [.. rows.Select(m => JsonSerializer.Deserialize<IntegrationEnvelope>(m.Envelope, IntegrationEnvelope.JsonOptions)!.DataAs<ClaimPosted>())];
    }

    [Fact]
    public async Task TheSpendingReportAddsTheApprovedClaimsFromTheDatabase()
    {
        var (context, _) = await TwoApprovedAsync(database, "report1");
        await using var _ = context;

        var report = (await new GetSpendingHandler(Repo<ExpenseClaim>(context), Repo<EmployeeCopy>(context), Companies(context)).Handle(new GetSpendingQuery("hq", 2027), Ct)).Value;
        var none = (await new GetSpendingHandler(Repo<ExpenseClaim>(context), Repo<EmployeeCopy>(context), Companies(context)).Handle(new GetSpendingQuery("HQ", 2026), Ct)).Value;

        (report.Currency, report.Claims, report.Total).ShouldBe(("EGP", 2, 200m));
        report.CategoryTotals.ShouldBe([60m, 140m]);
        report.Months[2].Total.ShouldBe(200m);
        report.Employees.ShouldHaveSingleItem().EmployeeName.ShouldBe("Sara Ali / سارة علي");
        none.Claims.ShouldBe(0);
    }

    [Fact]
    public async Task BookingAClaimPublishesOneClaimPostedEventWithTotalsPerCategory()
    {
        var (context, claims) = await TwoApprovedAsync(database, "report2");
        await using var _ = context;
        var before = await context.Set<OutboxMessage>().Select(m => m.Id).ToListAsync(Ct);
        var poster = new PostClaimHandler(Repo<ExpenseClaim>(context), Repo<ExpenseCategory>(context), Repo<EmployeeCopy>(context), new Access("carl"), EventsOf(context));
        await poster.Handle(new PostClaimCommand("HQ", claims[0].Id, claims[0].Version), Ct);
        var handler = new EntryPostedHandler(Repo<ExpenseClaim>(context), Repo<PettyCashFloat>(context), Repo<ExpenseCategory>(context), EventsOf(context));
        var document = new DocumentRef("erp-expenses", "expense-claim", $"HQ:{claims[0].Id}", 1);

        await handler.HandleAsync(Envelope(new EntryPosted(document, "HQ", "JE-5", new DateOnly(2027, 3, 15))), Ct);
        await context.SaveChangesAsync(Ct);
        await handler.HandleAsync(Envelope(new EntryPosted(document, "HQ", "JE-5", new DateOnly(2027, 3, 15))), Ct);   // a repeat
        await context.SaveChangesAsync(Ct);

        var sent = (await PostedSinceAsync(context, before)).ShouldHaveSingleItem();
        (sent.CompanyCode, sent.ClaimId, sent.Number, sent.Date, sent.EntryNumber, sent.Version, sent.Total).ShouldBe(("HQ", claims[0].Id, $"EX-{claims[0].Id:000000}", new DateOnly(2027, 3, 15), "JE-5", 1, 160m));
        sent.Categories.Select(c => (c.CategoryCode, c.Amount)).ToArray().ShouldBe([("MEALS", 60m), ("TRAVEL", 100m)]);
    }

    [Fact]
    public async Task AClaimWithProjectLinesAsksForTheCostCentreAndPublishesTheCostPerProject()
    {
        var (context, _) = await TwoApprovedAsync(database, "projectcost");
        await using var _c = context;
        var day = new DateOnly(2027, 3, 10);
        var created = (await new CreateClaimHandler(Repo<ExpenseClaim>(context), Repo<ExpenseCategory>(context), Repo<EmployeeCopy>(context), Companies(context), new Access("ann"), new Clock())
            .Handle(new CreateClaimCommand("HQ", "E-001", new ClaimInput("Site visit", [
                new ClaimLineInput(day, "TRAVEL", "Taxi", 114m, 14m, null, "web-1"),
                new ClaimLineInput(day, "TRAVEL", "Train", 50m, 0m, null, null),
                new ClaimLineInput(day, "MEALS", "Lunch", 30m, 0m, null, "WEB-1")])), Ct)).Value;
        created.Lines.Select(l => l.ProjectCode).ToArray().ShouldBe(["WEB-1", null, "WEB-1"]);
        MoveClaimHandler Move(string user) => new(Repo<ExpenseClaim>(context), Repo<EmployeeCopy>(context), new Access(user), new Clock());
        var submitted = (await Move("ann").Handle(new MoveClaimCommand("HQ", created.Id, created.Version, ClaimStep.Submit), Ct)).Value;
        var approved = (await Move("bob").Handle(new MoveClaimCommand("HQ", created.Id, submitted.Version, ClaimStep.Approve), Ct)).Value;
        var before = await context.Set<OutboxMessage>().Select(m => m.Id).ToListAsync(Ct);
        await new PostClaimHandler(Repo<ExpenseClaim>(context), Repo<ExpenseCategory>(context), Repo<EmployeeCopy>(context), new Access("carl"), EventsOf(context))
            .Handle(new PostClaimCommand("HQ", approved.Id, approved.Version), Ct);

        var request = await RequestSinceAsync(context, before);
        request.Lines.Where(l => l.Role.StartsWith("expense-")).Select(l => (l.Role, l.Amount, l.CostCentre)).ToArray()
            .ShouldBe([("expense-meals", 30m, "WEB-1"), ("expense-travel", 50m, null), ("expense-travel", 100m, "WEB-1")]);

        await new EntryPostedHandler(Repo<ExpenseClaim>(context), Repo<PettyCashFloat>(context), Repo<ExpenseCategory>(context), EventsOf(context))
            .HandleAsync(Envelope(new EntryPosted(new DocumentRef("erp-expenses", "expense-claim", $"HQ:{approved.Id}", 1), "HQ", "JE-9", day)), Ct);
        await context.SaveChangesAsync(Ct);
        var posted = (await PostedSinceAsync(context, before)).ShouldHaveSingleItem();
        posted.Projects!.ShouldHaveSingleItem().ShouldBe(new ProjectAmount("WEB-1", 130m));   // the VAT of travel is reclaimed, so 100 + 30
    }

    private static async Task<PostingRequested> RequestSinceAsync(ExpensesDbContext context, List<Guid> before)
    {
        context.ChangeTracker.Clear();
        var row = await context.Set<OutboxMessage>().Where(m => !before.Contains(m.Id) && m.Type == ExpensesEvents.PostingRequested).SingleAsync(Ct);
        return JsonSerializer.Deserialize<IntegrationEnvelope>(row.Envelope, IntegrationEnvelope.JsonOptions)!.DataAs<PostingRequested>();
    }

    [Fact]
    public async Task AReplaySendsTheEventAgainForEveryBookedClaimOnly()
    {
        var (context, claims) = await TwoApprovedAsync(database, "report3");
        await using var _ = context;
        var poster = new PostClaimHandler(Repo<ExpenseClaim>(context), Repo<ExpenseCategory>(context), Repo<EmployeeCopy>(context), new Access("carl"), EventsOf(context));
        await poster.Handle(new PostClaimCommand("HQ", claims[0].Id, claims[0].Version), Ct);
        await new EntryPostedHandler(Repo<ExpenseClaim>(context), Repo<PettyCashFloat>(context), Repo<ExpenseCategory>(context), EventsOf(context))
            .HandleAsync(Envelope(new EntryPosted(new DocumentRef("erp-expenses", "expense-claim", $"HQ:{claims[0].Id}", 1), "HQ", "JE-5", new DateOnly(2027, 3, 15))), Ct);
        await context.SaveChangesAsync(Ct);
        var before = await context.Set<OutboxMessage>().Select(m => m.Id).ToListAsync(Ct);

        var replay = (await new ReplayHandler(Repo<ExpenseClaim>(context), Repo<ExpenseCategory>(context), Companies(context), EventsOf(context)).Handle(new ReplayCommand("hq"), Ct)).Value;

        replay.Sent.ShouldHaveSingleItem().ShouldBe(new ReplayCount(ExpensesEvents.ClaimPosted, 1));
        (await PostedSinceAsync(context, before)).ShouldHaveSingleItem().ClaimId.ShouldBe(claims[0].Id);
    }

    [Fact]
    public async Task TheFloatReportListsTheFloatsWithTheirBalances()
    {
        await using var context = database.For("report4");
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        context.Add(EmployeeCopy.Create("HQ", "E-001", "Sara Ali", "سارة علي", "active", null, 1));
        var item = PettyCashFloat.Create("HQ", "CASH-1", "EGP", new("Main safe", "الخزينة", "E-001", 1_000m));
        item.Replenish(400m, new DateOnly(2027, 3, 1), "cash", null, new DateOnly(2027, 3, 15), "ann", new DateTimeOffset(2027, 3, 15, 9, 0, 0, TimeSpan.Zero));
        context.Add(item);
        await context.SaveChangesAsync(Ct);

        var report = (await new GetFloatReportHandler(Repo<PettyCashFloat>(context), Repo<EmployeeCopy>(context), Companies(context)).Handle(new GetFloatReportQuery("HQ"), Ct)).Value;

        var row = report.Floats.ShouldHaveSingleItem();
        (row.Code, row.Balance, row.NotBooked, row.LastCount).ShouldBe(("CASH-1", 400m, 1, null));
        (report.Limit, report.Balance).ShouldBe((1_000m, 400m));
    }
}
