using ModularBlazor.Module.ERP.Expenses.Core.CategoryAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.ClaimAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Expenses.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Expenses.UseCases.Claims;

/// <summary>The words the API uses for a claim's status.</summary>
public static class ClaimWords
{
    /// <summary>What people read and say: EX-000042.</summary>
    public static string Number(int id) => $"EX-{id:000000}";

    public static string Name(ClaimStatus status) => status.ToString().ToLowerInvariant();

    /// <summary>Where a claim stands: its status, and for an approved claim whether Finance booked it ("posted") and whether it was paid ("paid").</summary>
    public static string Phase(ExpenseClaim c) => c.Status != ClaimStatus.Approved ? Name(c.Status) : c.IsPaid ? "paid" : c.LedgerStatus == LedgerStatus.Posted ? "posted" : "approved";

    public static string Name(LedgerStatus status) => status.ToString().ToLowerInvariant();

    /// <summary>The phase a list is filtered by, checked; null for all.</summary>
    public static string? PhaseFilter(string? word) => string.IsNullOrWhiteSpace(word) ? null : word.Trim().ToLowerInvariant() switch
    {
        var w and ("draft" or "submitted" or "approved" or "rejected" or "posted" or "paid") => w,
        _ => throw new DomainException("The status is draft, submitted, rejected, approved, posted or paid.")
    };
}

public sealed record ClaimLineDto(int Number, DateOnly Date, string CategoryCode, string? Description, decimal Amount, decimal VatAmount, string? ReceiptRef, string? ProjectCode)
{
    public static ClaimLineDto Of(ClaimLine l) => new(l.Number, l.Date, l.CategoryCode, l.Description, l.Amount, l.VatAmount, l.ReceiptRef, l.ProjectCode);
}

/// <param name="Status">The phase: draft, submitted, rejected, approved, posted (booked in Finance) or paid.</param>
public sealed record ClaimSummaryDto(int Id, string Number, string CompanyCode, string EmployeeNumber, string EmployeeName, string Purpose, string Status, string Currency, decimal Total, int Lines, DateTimeOffset CreatedAt);

/// <summary>
/// A claim with its lines. <c>Status</c> is the phase (see the summary); <c>CanBeDecidedByMe</c> is false for the person who submitted it. <c>LedgerStatus</c> and
/// <c>PaymentStatus</c> are none, pending, posted or rejected, with Finance's entry number or the reason it refused.
/// </summary>
public sealed record ClaimDto(
    int Id, string Number, string CompanyCode, string EmployeeNumber, string EmployeeName, string Purpose, string Status, string Currency, decimal Total, IReadOnlyList<ClaimLineDto> Lines,
    DateTimeOffset CreatedAt, string? CreatedBy, DateTimeOffset? SubmittedAt, string? SubmittedBy, DateTimeOffset? DecidedAt, string? DecidedBy, string? RejectedReason, bool CanBeDecidedByMe, int Version,
    string LedgerStatus = "none", string? LedgerEntry = null, string? LedgerCode = null, string? LedgerReason = null,
    string PaymentStatus = "none", string? PaymentEntry = null, string? PaymentCode = null, string? PaymentReason = null, DateOnly? PaidOn = null, string? PaidFrom = null, string? PaymentReference = null, string? PaidBy = null)
{
    internal static ClaimDto Of(ExpenseClaim c, string employeeName, string? me) => new(c.Id, ClaimWords.Number(c.Id), c.CompanyCode, c.EmployeeNumber, employeeName, c.Purpose, ClaimWords.Phase(c),
        c.Currency, c.Total, [.. c.Lines.OrderBy(l => l.Number).Select(ClaimLineDto.Of)], c.CreatedAt, c.CreatedBy, c.SubmittedAt, c.SubmittedBy, c.DecidedAt, c.DecidedBy, c.RejectedReason,
        c.Status == ClaimStatus.Submitted && (me is null || me != c.SubmittedBy), c.Version,
        ClaimWords.Name(c.LedgerStatus), c.LedgerEntry, c.LedgerCode, c.LedgerReason,
        ClaimWords.Name(c.PaymentStatus), c.PaymentEntry, c.PaymentCode, c.PaymentReason, c.PaidOn, c.PaidFrom, c.PaymentReference, c.PaidBy);
}

public sealed record PagedClaimsDto(IReadOnlyList<ClaimSummaryDto> Items, int Total);

/// <summary>One line as typed. The category code, date and amounts are checked by the claim.</summary>
public sealed record ClaimLineInput(DateOnly Date, string? CategoryCode, string? Description, decimal Amount, decimal VatAmount, string? ReceiptRef, string? ProjectCode)
{
    internal ClaimLineDetails ToDetails() => new(Date, CategoryCode, Description, Amount, VatAmount, ReceiptRef, ProjectCode);
}

public sealed record ClaimInput(string? Purpose, IReadOnlyList<ClaimLineInput> Lines);

/// <summary>An employee as a claim knows them: number, name, whether still employed.</summary>
public sealed record ClaimEmployeeDto(string CompanyCode, string Number, string NameEn, string NameAr, string Status)
{
    public static ClaimEmployeeDto Of(EmployeeCopy e) => new(e.CompanyCode, e.Number, e.NameEn, e.NameAr, e.Status);
}

internal static class ClaimNames
{
    public static string Employee(EmployeeCopy? e, string number) => e is null ? number : $"{e.NameEn} / {e.NameAr}";
}

public sealed record ListClaimEmployeesQuery(string Company, string? Search) : IQuery<IReadOnlyList<ClaimEmployeeDto>>;

public sealed class ListClaimEmployeesHandler(IReadRepository<EmployeeCopy> copies) : IQueryHandler<ListClaimEmployeesQuery, IReadOnlyList<ClaimEmployeeDto>>
{
    public const int Take = 100;

    public async ValueTask<IReadOnlyList<ClaimEmployeeDto>> Handle(ListClaimEmployeesQuery query, CancellationToken ct) =>
        [.. (await copies.ListAsync(new EmployeeCopiesSpec(query.Company.Trim().ToUpperInvariant(), query.Search, Take), ct)).Select(ClaimEmployeeDto.Of)];
}

public sealed record ListClaimsQuery(string Company, string? Status, string? Employee, bool Mine, int Skip, int Take) : IQuery<Result<PagedClaimsDto>>;

public sealed class ListClaimsHandler(IReadRepository<ExpenseClaim> claims, IReadRepository<EmployeeCopy> employees, CompanyDirectory companies, IAccessScopes access)
    : IQueryHandler<ListClaimsQuery, Result<PagedClaimsDto>>
{
    public const int MaxTake = 200;

    public async ValueTask<Result<PagedClaimsDto>> Handle(ListClaimsQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, PagedClaimsDto>();
        var status = ClaimWords.PhaseFilter(query.Status);
        var employee = string.IsNullOrWhiteSpace(query.Employee) ? null : query.Employee.Trim().ToUpperInvariant();
        var mine = query.Mine ? access.UserId ?? "" : null;
        var skip = Math.Max(0, query.Skip);
        var take = Math.Clamp(query.Take, 1, MaxTake);
        var total = await claims.CountAsync(new ClaimsOfCompanySpec(company.Value.Code, status, employee, mine), ct);
        var page = await claims.ListAsync(new ClaimsOfCompanySpec(company.Value.Code, status, employee, mine, skip, take), ct);
        var names = (await employees.ListAsync(new EmployeeCopiesSpec(company.Value.Code, null, 10_000), ct)).ToDictionary(e => e.Number);
        return new PagedClaimsDto([.. page.Select(c => new ClaimSummaryDto(c.Id, ClaimWords.Number(c.Id), c.CompanyCode, c.EmployeeNumber,
            ClaimNames.Employee(names.GetValueOrDefault(c.EmployeeNumber), c.EmployeeNumber), c.Purpose, ClaimWords.Phase(c), c.Currency, c.Total, c.Lines.Count, c.CreatedAt))], total);
    }
}

/// <summary>Finds a claim and the name of its employee; shared by the handlers that return one.</summary>
internal sealed class ClaimReader(IReadRepository<EmployeeCopy> employees, IAccessScopes access)
{
    public async Task<ClaimDto> DtoAsync(ExpenseClaim claim, CancellationToken ct) =>
        ClaimDto.Of(claim, ClaimNames.Employee(await employees.FirstOrDefaultAsync(new EmployeeCopyByNumberSpec(claim.CompanyCode, claim.EmployeeNumber), ct), claim.EmployeeNumber), access.UserId);
}

public sealed record GetClaimQuery(string Company, int Id) : IQuery<Result<ClaimDto>>;

public sealed class GetClaimHandler(IReadRepository<ExpenseClaim> claims, IReadRepository<EmployeeCopy> employees, IAccessScopes access) : IQueryHandler<GetClaimQuery, Result<ClaimDto>>
{
    public async ValueTask<Result<ClaimDto>> Handle(GetClaimQuery query, CancellationToken ct) =>
        await claims.FirstOrDefaultAsync(new ClaimByIdSpec(query.Company.Trim().ToUpperInvariant(), query.Id), ct) is { } claim
            ? await new ClaimReader(employees, access).DtoAsync(claim, ct)
            : Result<ClaimDto>.NotFound($"There is no claim {ClaimWords.Number(query.Id)} in {query.Company}.");
}

public sealed record CreateClaimCommand(string Company, string EmployeeNumber, ClaimInput Input) : ICommand<Result<ClaimDto>>;

/// <summary>Opens a claim for an employee the company has not seen leave, as a draft; lines may come now or later.</summary>
public sealed class CreateClaimHandler(IRepository<ExpenseClaim> claims, IReadRepository<ExpenseCategory> categories, IReadRepository<EmployeeCopy> employees, CompanyDirectory companies,
    IAccessScopes access, TimeProvider clock) : ICommandHandler<CreateClaimCommand, Result<ClaimDto>>
{
    public async ValueTask<Result<ClaimDto>> Handle(CreateClaimCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, ClaimDto>();
        var number = command.EmployeeNumber.Trim().ToUpperInvariant();
        var employee = await employees.FirstOrDefaultAsync(new EmployeeCopyByNumberSpec(company.Value.Code, number), ct);
        if (employee is null) return Result<ClaimDto>.NotFound($"There is no employee {number} in {company.Value.Code}.");
        if (employee.Status == "left") return Result<ClaimDto>.Conflict($"The employee {number} has left the company; a claim is not opened for them.");
        var now = clock.GetUtcNow();
        var claim = ExpenseClaim.Create(company.Value.Code, employee.Number, company.Value.BaseCurrency, command.Input.Purpose, access.UserId, now);
        claim.Edit(command.Input.Purpose, [.. command.Input.Lines.Select(l => l.ToDetails())],
            [.. await categories.ListAsync(new CategoriesOfCompanySpec(company.Value.Code), ct)], Core.Rules.LatestDate(now));
        await claims.AddAsync(claim, ct);
        return await new ClaimReader(employees, access).DtoAsync(claim, ct);
    }
}

public sealed record UpdateClaimCommand(string Company, int Id, int Version, ClaimInput Input) : ICommand<Result<ClaimDto>>;

public sealed class UpdateClaimHandler(IRepository<ExpenseClaim> claims, IReadRepository<ExpenseCategory> categories, IReadRepository<EmployeeCopy> employees, IAccessScopes access, TimeProvider clock)
    : ICommandHandler<UpdateClaimCommand, Result<ClaimDto>>
{
    public async ValueTask<Result<ClaimDto>> Handle(UpdateClaimCommand command, CancellationToken ct)
    {
        var company = command.Company.Trim().ToUpperInvariant();
        var claim = await claims.FirstOrDefaultAsync(new ClaimByIdSpec(company, command.Id), ct);
        if (claim is null) return Result<ClaimDto>.NotFound($"There is no claim {ClaimWords.Number(command.Id)} in {command.Company}.");
        if (claim.Version != command.Version) return Result<ClaimDto>.Conflict(Stale.Message($"The claim {ClaimWords.Number(claim.Id)}"));
        if (claim.Status != ClaimStatus.Draft) return Result<ClaimDto>.Conflict("Only a draft claim can be changed.");
        claim.Edit(command.Input.Purpose, [.. command.Input.Lines.Select(l => l.ToDetails())], [.. await categories.ListAsync(new CategoriesOfCompanySpec(company), ct)],
            Core.Rules.LatestDate(clock.GetUtcNow()));
        await claims.UpdateAsync(claim, ct);
        return await new ClaimReader(employees, access).DtoAsync(claim, ct);
    }
}

public enum ClaimStep { Submit, Approve, Reject, Reopen }

public sealed record MoveClaimCommand(string Company, int Id, int Version, ClaimStep Step, string? Reason = null) : ICommand<Result<ClaimDto>>;

/// <summary>Submit, approve, reject or reopen a claim. The person who submitted a claim cannot approve or reject it.</summary>
public sealed class MoveClaimHandler(IRepository<ExpenseClaim> claims, IReadRepository<EmployeeCopy> employees, IAccessScopes access, TimeProvider clock)
    : ICommandHandler<MoveClaimCommand, Result<ClaimDto>>
{
    public async ValueTask<Result<ClaimDto>> Handle(MoveClaimCommand command, CancellationToken ct)
    {
        var company = command.Company.Trim().ToUpperInvariant();
        var claim = await claims.FirstOrDefaultAsync(new ClaimByIdSpec(company, command.Id), ct);
        if (claim is null) return Result<ClaimDto>.NotFound($"There is no claim {ClaimWords.Number(command.Id)} in {command.Company}.");
        if (claim.Version != command.Version) return Result<ClaimDto>.Conflict(Stale.Message($"The claim {ClaimWords.Number(claim.Id)}"));
        var now = clock.GetUtcNow();
        try
        {
            switch (command.Step)
            {
                case ClaimStep.Submit: claim.Submit(access.UserId, now); break;
                case ClaimStep.Approve: claim.Approve(access.UserId, now); break;
                case ClaimStep.Reject: claim.Reject(command.Reason, access.UserId, now); break;
                default: claim.Reopen(); break;
            }
        }
        catch (DomainException ex) when (ex.Message.StartsWith("Only a", StringComparison.Ordinal) || ex.Message.Contains("cannot", StringComparison.Ordinal))
        {
            // A move the claim's state does not allow, or the same person deciding, conflicts with how things stand; a bad value (no reason, no lines) stays a bad request.
            return Result<ClaimDto>.Conflict(ex.Message);
        }
        await claims.UpdateAsync(claim, ct);
        return await new ClaimReader(employees, access).DtoAsync(claim, ct);
    }
}

public sealed record DeleteClaimCommand(string Company, int Id) : ICommand<Result>;

public sealed class DeleteClaimHandler(IRepository<ExpenseClaim> claims) : ICommandHandler<DeleteClaimCommand, Result>
{
    public async ValueTask<Result> Handle(DeleteClaimCommand command, CancellationToken ct)
    {
        var claim = await claims.FirstOrDefaultAsync(new ClaimByIdSpec(command.Company.Trim().ToUpperInvariant(), command.Id, false), ct);
        if (claim is null) return Result.NotFound($"There is no claim {ClaimWords.Number(command.Id)} in {command.Company}.");
        if (claim.Status != ClaimStatus.Draft) return Result.Conflict("Only a draft claim is deleted; a submitted, approved or rejected claim is kept.");
        await claims.DeleteAsync(claim, ct);
        return Result.Success();
    }
}
