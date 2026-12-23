using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Expenses.Core.CategoryAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.ClaimAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.PettyCashAggregate;
using ModularBlazor.Module.ERP.Expenses.UseCases.Claims;
using ModularBlazor.Module.ERP.Expenses.UseCases.Companies;
using ModularBlazor.Module.ERP.Expenses.UseCases.Ledger;

namespace ModularBlazor.Module.ERP.Expenses.UseCases.PettyCash;

public sealed record VoucherDto(
    int Number, string Text, string Kind, DateOnly Date, decimal Amount, decimal Effect, decimal BalanceAfter, string? CategoryCode, string? Description, decimal VatAmount,
    string? ReceiptRef, string? PaidFrom, string? Reference, decimal? Counted, string LedgerStatus, string? LedgerEntry, string? LedgerCode, string? LedgerReason, string? CreatedBy, DateTimeOffset CreatedAt)
{
    internal static VoucherDto Of(PettyCashFloat f, PettyCashVoucher v) => new(v.Number, f.NumberOf(v), v.Kind.ToString().ToLowerInvariant(), v.Date, v.Amount, v.Effect, v.BalanceAfter, v.CategoryCode,
        v.Description, v.VatAmount, v.ReceiptRef, v.PaidFrom, v.Reference, v.Counted, ClaimWords.Name(v.LedgerStatus), v.LedgerEntry, v.LedgerCode, v.LedgerReason, v.CreatedBy, v.CreatedAt);
}

public sealed record FloatSummaryDto(string CompanyCode, string Code, string NameEn, string NameAr, string CustodianNumber, string CustodianName, string Currency, decimal Limit, decimal Balance, bool IsActive, int Version);

/// <summary>A float with its latest vouchers (newest first, at most <see cref="FloatDto.MaxVouchers"/>); <c>VoucherCount</c> is all of them.</summary>
public sealed record FloatDto(
    string CompanyCode, string Code, string NameEn, string NameAr, string CustodianNumber, string CustodianName, string Currency, decimal Limit, decimal Balance, bool IsActive, int Version,
    int VoucherCount, IReadOnlyList<VoucherDto> Vouchers)
{
    public const int MaxVouchers = 200;

    internal static FloatDto Of(PettyCashFloat f, string custodianName) => new(f.CompanyCode, f.Code, f.NameEn, f.NameAr, f.CustodianNumber, custodianName, f.Currency, f.Limit, f.Balance, f.IsActive, f.Version,
        f.Vouchers.Count, [.. f.Vouchers.OrderByDescending(v => v.Number).Take(MaxVouchers).Select(v => VoucherDto.Of(f, v))]);
}

public sealed record FloatInput(string? NameEn, string? NameAr, string? CustodianNumber, decimal Limit)
{
    internal FloatDetails ToDetails() => new(NameEn, NameAr, CustodianNumber, Limit);
}

public sealed record SpendInput(DateOnly Date, string? CategoryCode, string? Description, decimal Amount, decimal VatAmount, string? ReceiptRef);

/// <param name="Amount">Null: up to the float's limit.</param>
public sealed record ReplenishInput(decimal? Amount, DateOnly Date, string? PaidFrom, string? Reference);

public sealed record CountInput(decimal Counted, DateOnly Date);

/// <summary>Reads a float's custodian, and refuses one who is not an employee of the company or has left.</summary>
internal sealed class Custodians(IReadRepository<EmployeeCopy> employees)
{
    public async Task<string> NameAsync(PettyCashFloat f, CancellationToken ct) =>
        await employees.FirstOrDefaultAsync(new EmployeeCopyByNumberSpec(f.CompanyCode, f.CustodianNumber), ct) is { } e ? $"{e.NameEn} / {e.NameAr}" : f.CustodianNumber;

    public async Task<Result?> CheckAsync(string company, string? number, CancellationToken ct)
    {
        var key = (number ?? "").Trim().ToUpperInvariant();
        var employee = await employees.FirstOrDefaultAsync(new EmployeeCopyByNumberSpec(company, key), ct);
        if (employee is null) return Result.NotFound($"There is no employee {key} in {company}.");
        return employee.Status == "left" ? Result.Conflict($"The employee {key} has left the company and cannot keep a float.") : null;
    }
}

public sealed record ListFloatsQuery(string Company) : IQuery<Result<IReadOnlyList<FloatSummaryDto>>>;

public sealed class ListFloatsHandler(IReadRepository<PettyCashFloat> floats, IReadRepository<EmployeeCopy> employees, CompanyDirectory companies) : IQueryHandler<ListFloatsQuery, Result<IReadOnlyList<FloatSummaryDto>>>
{
    public async ValueTask<Result<IReadOnlyList<FloatSummaryDto>>> Handle(ListFloatsQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<FloatSummaryDto>>();
        var names = (await employees.ListAsync(new EmployeeCopiesSpec(company.Value.Code, null, 10_000), ct)).ToDictionary(e => e.Number);
        return Result<IReadOnlyList<FloatSummaryDto>>.Success([.. (await floats.ListAsync(new FloatsOfCompanySpec(company.Value.Code), ct)).Select(f =>
            new FloatSummaryDto(f.CompanyCode, f.Code, f.NameEn, f.NameAr, f.CustodianNumber, names.TryGetValue(f.CustodianNumber, out var e) ? $"{e.NameEn} / {e.NameAr}" : f.CustodianNumber,
                f.Currency, f.Limit, f.Balance, f.IsActive, f.Version))]);
    }
}

public sealed record GetFloatQuery(string Company, string Code) : IQuery<Result<FloatDto>>;

public sealed class GetFloatHandler(IReadRepository<PettyCashFloat> floats, IReadRepository<EmployeeCopy> employees) : IQueryHandler<GetFloatQuery, Result<FloatDto>>
{
    public async ValueTask<Result<FloatDto>> Handle(GetFloatQuery query, CancellationToken ct) =>
        await floats.FirstOrDefaultAsync(new FloatByCodeSpec(query.Company.Trim().ToUpperInvariant(), query.Code.Trim().ToUpperInvariant(), true), ct) is { } f
            ? FloatDto.Of(f, await new Custodians(employees).NameAsync(f, ct))
            : Result<FloatDto>.NotFound($"There is no float {query.Code} in {query.Company}.");
}

public sealed record CreateFloatCommand(string Company, string Code, FloatInput Input) : ICommand<Result<FloatDto>>;

public sealed class CreateFloatHandler(IRepository<PettyCashFloat> floats, IReadRepository<EmployeeCopy> employees, CompanyDirectory companies) : ICommandHandler<CreateFloatCommand, Result<FloatDto>>
{
    public async ValueTask<Result<FloatDto>> Handle(CreateFloatCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, FloatDto>();
        var item = PettyCashFloat.Create(company.Value.Code, command.Code, company.Value.BaseCurrency, command.Input.ToDetails());
        if (await new Custodians(employees).CheckAsync(item.CompanyCode, item.CustodianNumber, ct) is { } refusal) return refusal.As<FloatDto>();
        if (await floats.FirstOrDefaultAsync(new FloatByCodeSpec(item.CompanyCode, item.Code), ct) is not null)
            return Result<FloatDto>.Conflict($"The float {item.Code} already exists in {item.CompanyCode}.");
        await floats.AddAsync(item, ct);
        return FloatDto.Of(item, await new Custodians(employees).NameAsync(item, ct));
    }
}

public sealed record UpdateFloatCommand(string Company, string Code, int Version, FloatInput Input, bool IsActive) : ICommand<Result<FloatDto>>;

public sealed class UpdateFloatHandler(IRepository<PettyCashFloat> floats, IReadRepository<EmployeeCopy> employees) : ICommandHandler<UpdateFloatCommand, Result<FloatDto>>
{
    public async ValueTask<Result<FloatDto>> Handle(UpdateFloatCommand command, CancellationToken ct)
    {
        var company = command.Company.Trim().ToUpperInvariant();
        var item = await floats.FirstOrDefaultAsync(new FloatByCodeSpec(company, command.Code.Trim().ToUpperInvariant(), true), ct);
        if (item is null) return Result<FloatDto>.NotFound($"There is no float {command.Code} in {command.Company}.");
        if (item.Version != command.Version) return Result<FloatDto>.Conflict(Stale.Message($"The float {item.Code}"));
        if (await new Custodians(employees).CheckAsync(company, command.Input.CustodianNumber, ct) is { } refusal) return refusal.As<FloatDto>();
        item.Update(command.Input.ToDetails(), command.IsActive);
        await floats.UpdateAsync(item, ct);
        return FloatDto.Of(item, await new Custodians(employees).NameAsync(item, ct));
    }
}

public enum VoucherAction { Spend, Replenish, Count, Resend }

/// <summary>One command for the four things done to a float's cash; only the fields of the chosen action are read.</summary>
public sealed record MoveFloatCommand(string Company, string Code, int Version, VoucherAction Action, SpendInput? Spend = null, ReplenishInput? Replenish = null, CountInput? Count = null, int VoucherNumber = 0)
    : ICommand<Result<FloatDto>>;

/// <summary>Spend, replenish, count or send a refused voucher again. The voucher's request to Finance is saved with the float in one transaction.</summary>
public sealed class MoveFloatHandler(
    IRepository<PettyCashFloat> floats, IReadRepository<ExpenseCategory> categories, IReadRepository<EmployeeCopy> employees, IAccessScopes access, IIntegrationEvents events, TimeProvider clock)
    : ICommandHandler<MoveFloatCommand, Result<FloatDto>>
{
    public async ValueTask<Result<FloatDto>> Handle(MoveFloatCommand command, CancellationToken ct)
    {
        var company = command.Company.Trim().ToUpperInvariant();
        var petty = await floats.FirstOrDefaultAsync(new FloatByCodeSpec(company, command.Code.Trim().ToUpperInvariant(), true), ct);
        if (petty is null) return Result<FloatDto>.NotFound($"There is no float {command.Code} in {command.Company}.");
        if (petty.Version != command.Version) return Result<FloatDto>.Conflict(Stale.Message($"The float {petty.Code}"));
        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var all = (IReadOnlyCollection<ExpenseCategory>)[.. await categories.ListAsync(new CategoriesOfCompanySpec(company), ct)];

        PettyCashVoucher voucher;
        try
        {
            voucher = command.Action switch
            {
                VoucherAction.Spend when command.Spend is { } s => petty.Spend(new SpendDetails(s.Date, s.CategoryCode, s.Description, s.Amount, s.VatAmount, s.ReceiptRef), all, today, access.UserId, now),
                VoucherAction.Replenish when command.Replenish is { } p => petty.Replenish(p.Amount, p.Date, p.PaidFrom, p.Reference, today, access.UserId, now),
                VoucherAction.Count when command.Count is { } c => petty.Count(c.Counted, c.Date, today, access.UserId, now),
                VoucherAction.Resend => petty.Resend(command.VoucherNumber),
                _ => throw new DomainException("What to do with the float is missing.")
            };
        }
        catch (DomainException ex) when (ex.Message.StartsWith("Only a voucher", StringComparison.Ordinal) || ex.Message.Contains("switched off", StringComparison.Ordinal) || ex.Message.StartsWith("There is no voucher", StringComparison.Ordinal))
        {
            return ex.Message.StartsWith("There is no voucher", StringComparison.Ordinal) ? Result<FloatDto>.NotFound(ex.Message) : Result<FloatDto>.Conflict(ex.Message);
        }

        LedgerRequests.Send(events, petty, voucher, all);
        await floats.UpdateAsync(petty, ct);
        return FloatDto.Of(petty, await new Custodians(employees).NameAsync(petty, ct));
    }
}
