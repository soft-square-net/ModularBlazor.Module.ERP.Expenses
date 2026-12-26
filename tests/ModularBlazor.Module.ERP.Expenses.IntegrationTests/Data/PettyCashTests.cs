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
using ModularBlazor.Module.ERP.Expenses.UseCases.Companies;
using ModularBlazor.Module.ERP.Expenses.UseCases.Ledger;
using ModularBlazor.Module.ERP.Expenses.UseCases.PettyCash;

namespace ModularBlazor.Module.ERP.Expenses.IntegrationTests.Data;

/// <summary>Petty cash floats on a real PostgreSQL with the platform's real outbox: vouchers are saved with their request to Finance.</summary>
public sealed class PettyCashTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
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

    private static async Task<ExpensesDbContext> WithCompanyAsync(PostgreSqlDatabase database, string tenant)
    {
        var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        context.Add(EmployeeCopy.Create("HQ", "E-001", "Sara Ali", "سارة علي", "active", null, 1));
        context.Add(EmployeeCopy.Create("HQ", "E-002", "Omar Hassan", "عمر حسن", "left", null, 1));
        context.Add(ExpenseCategory.Create("HQ", "TRAVEL", new("Travel", "سفر", false, true)));
        await context.SaveChangesAsync(Ct);
        return context;
    }

    private static CreateFloatHandler Creator(ExpensesDbContext c) => new(Repo<PettyCashFloat>(c), Repo<EmployeeCopy>(c), new CompanyDirectory(Repo<CompanyCopy>(c), new NoCompanies()));

    private static MoveFloatHandler Mover(ExpensesDbContext c) => new(Repo<PettyCashFloat>(c), Repo<ExpenseCategory>(c), Repo<EmployeeCopy>(c), new Access("carl"), EventsOf(c), new Clock());

    private static GetFloatHandler Getter(ExpensesDbContext c) => new(Repo<PettyCashFloat>(c), Repo<EmployeeCopy>(c));

    private static readonly DateOnly Today = new(2027, 3, 15);

    private static async Task<FloatDto> NewFloatAsync(ExpensesDbContext c, string code = "CASH-1") =>
        (await Creator(c).Handle(new CreateFloatCommand("hq", code, new FloatInput("Main safe", "الخزينة", "e-001", 1_000m)), Ct)).Value;

    private static Task<Result<FloatDto>> MoveAsync(ExpensesDbContext c, FloatDto f, VoucherAction action, SpendInput? spend = null, ReplenishInput? put = null, CountInput? count = null, int voucher = 0) =>
        Mover(c).Handle(new MoveFloatCommand("HQ", f.Code, f.Version, action, spend, put, count, voucher), Ct).AsTask();

    private static Task<List<Guid>> OutboxAsync(ExpensesDbContext context) => context.Set<OutboxMessage>().Select(m => m.Id).ToListAsync(Ct);

    private static async Task<List<PostingRequested>> SentSinceAsync(ExpensesDbContext context, List<Guid> before)
    {
        context.ChangeTracker.Clear();
        var rows = await context.Set<OutboxMessage>().Where(m => !before.Contains(m.Id)).ToListAsync(Ct);
        return [.. rows.Select(m => JsonSerializer.Deserialize<IntegrationEnvelope>(m.Envelope, IntegrationEnvelope.JsonOptions)!.DataAs<PostingRequested>())];
    }

    private static IntegrationEnvelope Envelope(string type, object body) =>
        new(Guid.NewGuid(), type, "t", "entry", DateTimeOffset.UnixEpoch, "test", "erp-finance", JsonSerializer.SerializeToElement(body, body.GetType(), IntegrationEnvelope.JsonOptions));

    [Fact]
    public async Task AFloatIsCreatedWithItsCustodianAndTwiceOrForAnEmployeeWhoLeftIsRefused()
    {
        await using var context = await WithCompanyAsync(database, "petty1");

        var created = await NewFloatAsync(context);
        var twice = await Creator(context).Handle(new CreateFloatCommand("HQ", "CASH-1", new FloatInput("A", null, "E-001", 10m)), Ct);
        var left = await Creator(context).Handle(new CreateFloatCommand("HQ", "CASH-2", new FloatInput("A", null, "E-002", 10m)), Ct);
        var unknown = await Creator(context).Handle(new CreateFloatCommand("HQ", "CASH-3", new FloatInput("A", null, "E-999", 10m)), Ct);

        (created.Code, created.CustodianName, created.Currency, created.Balance).ShouldBe(("CASH-1", "Sara Ali / سارة علي", "EGP", 0m));
        (twice.Status, left.Status, unknown.Status).ShouldBe((ResultStatus.Conflict, ResultStatus.Conflict, ResultStatus.NotFound));
    }

    [Fact]
    public async Task EachVoucherWritesItsRequestWithTheRolesInTheSameSave()
    {
        await using var context = await WithCompanyAsync(database, "petty2");
        var created = await NewFloatAsync(context);
        var before = await OutboxAsync(context);

        var filled = (await MoveAsync(context, created, VoucherAction.Replenish, put: new ReplenishInput(null, Today, "bank", "T-1"))).Value;
        var spent = (await MoveAsync(context, filled, VoucherAction.Spend, spend: new SpendInput(Today, "travel", "Taxi", 114m, 14m, null))).Value;
        var counted = (await MoveAsync(context, spent, VoucherAction.Count, count: new CountInput(880m, Today))).Value;

        (filled.Balance, spent.Balance, counted.Balance, counted.VoucherCount).ShouldBe((1_000m, 886m, 880m, 3));
        var sent = await SentSinceAsync(context, before);
        sent.Select(s => (s.Document.DocumentType, s.Document.DocumentId, s.Document.Version)).ToArray()
            .ShouldBe([("petty-cash-replenish", "HQ:CASH-1:1", 1), ("petty-cash-expense", "HQ:CASH-1:2", 1), ("petty-cash-count", "HQ:CASH-1:3", 1)]);
        sent[0].Lines.Select(l => (l.Role, l.Amount)).ToArray().ShouldBe([("petty-cash-float", 1_000m), ("payment-bank", 1_000m)]);
        sent[1].Lines.Select(l => (l.Role, l.Amount)).ToArray().ShouldBe([("expense-travel", 100m), ("input-vat", 14m), ("petty-cash-float", 114m)]);
        sent[2].Lines.Select(l => (l.Role, l.Amount)).ToArray().ShouldBe([("petty-cash-float", -6m), ("petty-cash-difference", -6m)]);
    }

    [Fact]
    public async Task ARefusedMoveSavesNothingAndNoRequest()
    {
        await using var context = await WithCompanyAsync(database, "petty3");
        var filled = (await MoveAsync(context, await NewFloatAsync(context), VoucherAction.Replenish, put: new ReplenishInput(200m, Today, "cash", null))).Value;
        var before = await OutboxAsync(context);

        await Should.ThrowAsync<DomainException>(() => MoveAsync(context, filled, VoucherAction.Spend, spend: new SpendInput(Today, "TRAVEL", "Taxi", 500m, 0m, null)));
        var stale = await MoveAsync(context, await NewFloatAsync(context, "CASH-2"), VoucherAction.Replenish, put: new ReplenishInput(10m, Today, "cash", null));
        var old = await Mover(context).Handle(new MoveFloatCommand("HQ", "CASH-1", 0, VoucherAction.Count, Count: new CountInput(1m, Today)), Ct);

        stale.IsSuccess.ShouldBeTrue();
        old.Status.ShouldBe(ResultStatus.Conflict);
        var saved = (await Getter(context).Handle(new GetFloatQuery("HQ", "CASH-1"), Ct)).Value;
        (saved.Balance, saved.VoucherCount).ShouldBe((200m, 1));
        (await SentSinceAsync(context, before)).ShouldHaveSingleItem().Document.DocumentId.ShouldBe("HQ:CASH-2:1");
    }

    [Fact]
    public async Task FinancesAnswersBookOrRefuseAVoucherAndARefusedOneIsSentAgain()
    {
        await using var context = await WithCompanyAsync(database, "petty4");
        var put = (await MoveAsync(context, await NewFloatAsync(context), VoucherAction.Replenish, put: new ReplenishInput(300m, Today, "cash", null))).Value;
        var posted = new EntryPostedHandler(Repo<ExpenseClaim>(context), Repo<PettyCashFloat>(context), Repo<ExpenseCategory>(context), EventsOf(context));
        var rejected = new PostingRejectedHandler(Repo<ExpenseClaim>(context), Repo<PettyCashFloat>(context));
        var document = new DocumentRef("erp-expenses", "petty-cash-replenish", "HQ:CASH-1:1", 1);

        await rejected.HandleAsync(Envelope(ExpensesEvents.PostingRejected, new PostingRejected(document, "HQ", "no-rule", "No posting rule for petty-cash-float")), Ct);
        await context.SaveChangesAsync(Ct);
        var refused = (await Getter(context).Handle(new GetFloatQuery("HQ", "CASH-1"), Ct)).Value;
        var before = await OutboxAsync(context);
        var again = (await MoveAsync(context, refused, VoucherAction.Resend, voucher: 1)).Value;
        await posted.HandleAsync(Envelope(ExpensesEvents.EntryPosted, new EntryPosted(document, "HQ", "JE-OLD", Today)), Ct);   // the first send's answer: ignored
        await context.SaveChangesAsync(Ct);
        var stale = (await Getter(context).Handle(new GetFloatQuery("HQ", "CASH-1"), Ct)).Value;
        await posted.HandleAsync(Envelope(ExpensesEvents.EntryPosted, new EntryPosted(document with { Version = 2 }, "HQ", "JE-8", Today)), Ct);
        await context.SaveChangesAsync(Ct);
        var booked = (await Getter(context).Handle(new GetFloatQuery("HQ", "CASH-1"), Ct)).Value;
        var noThird = await MoveAsync(context, booked, VoucherAction.Resend, voucher: 1);
        var missing = await MoveAsync(context, booked, VoucherAction.Resend, voucher: 9);

        (put.Vouchers[0].LedgerStatus, refused.Vouchers[0].LedgerStatus, refused.Vouchers[0].LedgerCode, refused.Vouchers[0].LedgerReason).ShouldBe(("pending", "rejected", "no-rule", "No posting rule for petty-cash-float"));
        again.Vouchers[0].LedgerStatus.ShouldBe("pending");
        (await SentSinceAsync(context, before)).ShouldHaveSingleItem().Document.Version.ShouldBe(2);
        stale.Vouchers[0].LedgerStatus.ShouldBe("pending");
        (booked.Vouchers[0].LedgerStatus, booked.Vouchers[0].LedgerEntry).ShouldBe(("posted", "JE-8"));
        (noThird.Status, missing.Status).ShouldBe((ResultStatus.Conflict, ResultStatus.NotFound));
    }

    [Fact]
    public async Task AnotherCompanysOrModulesAnswerIsIgnored()
    {
        await using var context = await WithCompanyAsync(database, "petty5");
        await MoveAsync(context, await NewFloatAsync(context), VoucherAction.Replenish, put: new ReplenishInput(300m, Today, "cash", null));
        var posted = new EntryPostedHandler(Repo<ExpenseClaim>(context), Repo<PettyCashFloat>(context), Repo<ExpenseCategory>(context), EventsOf(context));

        await posted.HandleAsync(Envelope(ExpensesEvents.EntryPosted, new EntryPosted(new DocumentRef("erp-payroll", "petty-cash-replenish", "HQ:CASH-1:1", 1), "HQ", "JE-X", Today)), Ct);
        await posted.HandleAsync(Envelope(ExpensesEvents.EntryPosted, new EntryPosted(new DocumentRef("erp-expenses", "petty-cash-replenish", "OTHER:CASH-1:1", 1), "HQ", "JE-Y", Today)), Ct);
        await context.SaveChangesAsync(Ct);

        (await Getter(context).Handle(new GetFloatQuery("HQ", "CASH-1"), Ct)).Value.Vouchers[0].LedgerStatus.ShouldBe("pending");
    }
}
