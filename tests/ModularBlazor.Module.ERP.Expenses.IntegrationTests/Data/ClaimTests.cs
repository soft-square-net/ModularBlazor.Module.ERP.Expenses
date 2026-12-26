using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Expenses.Core.CategoryAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.ClaimAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Expenses.Infrastructure.Data;
using ModularBlazor.Module.ERP.Expenses.UseCases;
using ModularBlazor.Module.ERP.Expenses.UseCases.Categories;
using ModularBlazor.Module.ERP.Expenses.UseCases.Claims;
using ModularBlazor.Module.ERP.Expenses.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Expenses.IntegrationTests.Data;

/// <summary>Categories and claims on a real PostgreSQL built by the module's migrations, through the handlers.</summary>
public sealed class ClaimTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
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

    private static async Task<ExpensesDbContext> SeededAsync(PostgreSqlDatabase database, string tenant)
    {
        var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        context.Add(EmployeeCopy.Create("HQ", "E-001", "Sara Ali", "سارة علي", "active", null, 1));
        context.Add(EmployeeCopy.Create("HQ", "E-002", "Omar Hassan", "عمر حسن", "left", new DateOnly(2027, 1, 31), 1));
        context.Add(ExpenseCategory.Create("HQ", "TRAVEL", new("Travel", "سفر", false, true)));
        context.Add(ExpenseCategory.Create("HQ", "MEALS", new("Meals", "وجبات", true, false)));
        await context.SaveChangesAsync(Ct);
        return context;
    }

    private static CompanyDirectory Companies(ExpensesDbContext c) => new(Repo<CompanyCopy>(c), new NoCompanies());

    private static ClaimInput Input(string purpose = "Cairo trip", decimal amount = 100m) =>
        new(purpose, [new ClaimLineInput(new DateOnly(2027, 3, 10), "travel", "Taxi", amount, 14m, null, null)]);

    private static async Task<ClaimDto> CreateAsync(ExpensesDbContext c, string user, ClaimInput? input = null) =>
        (await new CreateClaimHandler(Repo<ExpenseClaim>(c), Repo<ExpenseCategory>(c), Repo<EmployeeCopy>(c), Companies(c), new Access(user), new Clock())
            .Handle(new CreateClaimCommand("hq", "e-001", input ?? Input()), Ct)).Value;

    private static async Task<Result<ClaimDto>> MoveAsync(ExpensesDbContext c, string user, ClaimDto claim, ClaimStep step, string? reason = null) =>
        await new MoveClaimHandler(Repo<ExpenseClaim>(c), Repo<EmployeeCopy>(c), new Access(user), new Clock())
            .Handle(new MoveClaimCommand("HQ", claim.Id, claim.Version, step, reason), Ct);

    [Fact]
    public async Task CategoriesAreCreatedUniquePerCompanyAndChangedByVersion()
    {
        await using var context = await SeededAsync(database, "claim1");
        var create = new CreateCategoryHandler(Repo<ExpenseCategory>(context), Companies(context));

        var made = await create.Handle(new CreateCategoryCommand("hq", "office", new CategoryInput("Office", null, false, true)), Ct);
        var again = await create.Handle(new CreateCategoryCommand("HQ", "OFFICE", new CategoryInput("Office", null, false, true)), Ct);
        var stale = await new UpdateCategoryHandler(Repo<ExpenseCategory>(context)).Handle(new UpdateCategoryCommand("HQ", "OFFICE", 7, new CategoryInput("X", null, false, false), true), Ct);
        var changed = await new UpdateCategoryHandler(Repo<ExpenseCategory>(context)).Handle(new UpdateCategoryCommand("HQ", "OFFICE", 0, new CategoryInput("Office supplies", "مستلزمات", true, true), false), Ct);

        made.Value.Code.ShouldBe("OFFICE");
        again.Status.ShouldBe(ResultStatus.Conflict);
        stale.Status.ShouldBe(ResultStatus.Conflict);
        (changed.Value.NameEn, changed.Value.IsActive, changed.Value.ReceiptRequired, changed.Value.Version).ShouldBe(("Office supplies", false, true, 1));
        (await new ListCategoriesHandler(Repo<ExpenseCategory>(context), Companies(context)).Handle(new ListCategoriesQuery("HQ"), Ct)).Value.Select(c => c.Code).ShouldBe(["MEALS", "OFFICE", "TRAVEL"]);
    }

    [Fact]
    public async Task ACategoryOfAnUnknownCompanyIsNotFound()
    {
        await using var context = await SeededAsync(database, "claim2");

        var result = await new ListCategoriesHandler(Repo<ExpenseCategory>(context), Companies(context)).Handle(new ListCategoriesQuery("NOPE"), Ct);

        result.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task AClaimIsWrittenSubmittedApprovedByASecondPersonAndLocked()
    {
        await using var context = await SeededAsync(database, "claim3");

        var draft = await CreateAsync(context, "ann");
        var submitted = await MoveAsync(context, "ann", draft, ClaimStep.Submit);
        var byTheSame = await MoveAsync(context, "ann", submitted.Value, ClaimStep.Approve);
        var byAnother = await MoveAsync(context, "bob", submitted.Value, ClaimStep.Approve);
        var edit = await new UpdateClaimHandler(Repo<ExpenseClaim>(context), Repo<ExpenseCategory>(context), Repo<EmployeeCopy>(context), new Access("ann"), new Clock())
            .Handle(new UpdateClaimCommand("HQ", draft.Id, byAnother.Value.Version, Input("Other")), Ct);
        var delete = await new DeleteClaimHandler(Repo<ExpenseClaim>(context)).Handle(new DeleteClaimCommand("HQ", draft.Id), Ct);

        (draft.Number, draft.Status, draft.EmployeeName, draft.Currency, draft.Total).ShouldBe(("EX-" + draft.Id.ToString("000000"), "draft", "Sara Ali / سارة علي", "EGP", 100m));
        (submitted.Value.Status, submitted.Value.CanBeDecidedByMe).ShouldBe(("submitted", false));
        byTheSame.Status.ShouldBe(ResultStatus.Conflict);
        byTheSame.Errors.Single().ShouldContain("cannot approve");
        (byAnother.Value.Status, byAnother.Value.DecidedBy).ShouldBe(("approved", "bob"));
        edit.Status.ShouldBe(ResultStatus.Conflict);
        delete.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task ARejectedClaimIsReopenedCorrectedAndSubmittedAgain()
    {
        await using var context = await SeededAsync(database, "claim4");
        var draft = await CreateAsync(context, "ann");
        var submitted = (await MoveAsync(context, "ann", draft, ClaimStep.Submit)).Value;

        var rejected = await MoveAsync(context, "bob", submitted, ClaimStep.Reject, "Receipt missing");
        var reopened = await MoveAsync(context, "ann", rejected.Value, ClaimStep.Reopen);
        var edited = await new UpdateClaimHandler(Repo<ExpenseClaim>(context), Repo<ExpenseCategory>(context), Repo<EmployeeCopy>(context), new Access("ann"), new Clock())
            .Handle(new UpdateClaimCommand("HQ", draft.Id, reopened.Value.Version, Input("Cairo trip, corrected", 120m)), Ct);
        var again = await MoveAsync(context, "ann", edited.Value, ClaimStep.Submit);

        (rejected.Value.Status, rejected.Value.RejectedReason).ShouldBe(("rejected", "Receipt missing"));
        reopened.Value.Status.ShouldBe("draft");
        (edited.Value.Total, edited.Value.Purpose).ShouldBe((120m, "Cairo trip, corrected"));
        (again.Value.Status, again.Value.RejectedReason).ShouldBe(("submitted", null));
    }

    [Fact]
    public async Task AStaleVersionAndAWrongMoveAreConflicts()
    {
        await using var context = await SeededAsync(database, "claim5");
        var draft = await CreateAsync(context, "ann");
        await MoveAsync(context, "ann", draft, ClaimStep.Submit);

        var stale = await MoveAsync(context, "ann", draft, ClaimStep.Submit);
        var approveADraft = await MoveAsync(context, "bob", (await new GetClaimHandler(Repo<ExpenseClaim>(context), Repo<EmployeeCopy>(context), new Access("bob")).Handle(new GetClaimQuery("HQ", draft.Id), Ct)).Value, ClaimStep.Reopen);

        stale.Status.ShouldBe(ResultStatus.Conflict);
        approveADraft.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task ALeftOrUnknownEmployeeGetsNoClaimAndABadLineIsRefused()
    {
        await using var context = await SeededAsync(database, "claim6");
        var create = new CreateClaimHandler(Repo<ExpenseClaim>(context), Repo<ExpenseCategory>(context), Repo<EmployeeCopy>(context), Companies(context), new Access("ann"), new Clock());

        var left = await create.Handle(new CreateClaimCommand("HQ", "E-002", Input()), Ct);
        var unknown = await create.Handle(new CreateClaimCommand("HQ", "E-099", Input()), Ct);
        var meals = new ClaimInput("Lunch", [new ClaimLineInput(new DateOnly(2027, 3, 10), "MEALS", null, 80m, 0m, null, null)]);

        left.Status.ShouldBe(ResultStatus.Conflict);
        unknown.Status.ShouldBe(ResultStatus.NotFound);
        (await Should.ThrowAsync<DomainException>(async () => await create.Handle(new CreateClaimCommand("HQ", "E-001", meals), Ct))).Message.ShouldContain("receipt reference");
        (await context.Claims.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact]
    public async Task TheListIsNewestFirstFilteredByStatusAndOwnerAndPaged()
    {
        await using var context = await SeededAsync(database, "claim7");
        var first = await CreateAsync(context, "ann", Input("First"));
        await CreateAsync(context, "bob", Input("Second"));
        var third = await CreateAsync(context, "ann", Input("Third"));
        await MoveAsync(context, "ann", third, ClaimStep.Submit);
        ListClaimsHandler Handler(string user) => new(Repo<ExpenseClaim>(context), Repo<EmployeeCopy>(context), Companies(context), new Access(user));

        var all = (await Handler("ann").Handle(new ListClaimsQuery("HQ", null, null, false, 0, 50), Ct)).Value;
        var submitted = (await Handler("ann").Handle(new ListClaimsQuery("HQ", "submitted", null, false, 0, 50), Ct)).Value;
        var mine = (await Handler("bob").Handle(new ListClaimsQuery("HQ", null, null, true, 0, 50), Ct)).Value;
        var secondPage = (await Handler("ann").Handle(new ListClaimsQuery("HQ", null, "e-001", false, 2, 2), Ct)).Value;

        all.Items.Select(c => c.Purpose).ShouldBe(["Third", "Second", "First"]);
        all.Total.ShouldBe(3);
        submitted.Items.Select(c => c.Purpose).ShouldBe(["Third"]);
        mine.Items.Select(c => c.Purpose).ShouldBe(["Second"]);
        secondPage.Total.ShouldBe(3);
        secondPage.Items.Select(c => c.Id).ShouldBe([first.Id]);
        all.Items[0].EmployeeName.ShouldBe("Sara Ali / سارة علي");
    }

    [Fact]
    public async Task OnlyADraftIsDeletedAndTenantsDoNotSeeEachOthersClaims()
    {
        await using (var a = await SeededAsync(database, "claim8a"))
        {
            var draft = await CreateAsync(a, "ann");
            (await new DeleteClaimHandler(Repo<ExpenseClaim>(a)).Handle(new DeleteClaimCommand("HQ", draft.Id), Ct)).IsSuccess.ShouldBeTrue();
            await CreateAsync(a, "ann");
        }

        await using var b = await SeededAsync(database, "claim8b");
        (await b.Claims.CountAsync(Ct)).ShouldBe(0);
    }
}
