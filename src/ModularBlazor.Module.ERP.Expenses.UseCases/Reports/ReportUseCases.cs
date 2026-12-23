using System.Globalization;
using ModularBlazor.Module.ERP.Expenses.Core.CategoryAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.ClaimAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.PettyCashAggregate;
using ModularBlazor.Module.ERP.Expenses.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Expenses.UseCases.Reports;

public sealed record ExportDto(string FileName, byte[] Content);

public sealed record SpendingMonthDto(int Month, int Claims, IReadOnlyList<decimal> Amounts, decimal Total);

public sealed record SpendingEmployeeDto(string EmployeeNumber, string EmployeeName, int Claims, decimal Total);

/// <summary>
/// The approved claims of a year by the month they were approved, per category (the line amounts, VAT included) and per employee. A claim counts from its approval,
/// whether or not Finance has booked it yet. <c>Amounts</c> follow <c>Categories</c>.
/// </summary>
public sealed record SpendingReportDto(
    string CompanyCode, string Currency, int Year, IReadOnlyList<string> Categories, IReadOnlyList<SpendingMonthDto> Months, IReadOnlyList<decimal> CategoryTotals,
    IReadOnlyList<SpendingEmployeeDto> Employees, int Claims, decimal Total);

public sealed record FloatReportRowDto(string Code, string NameEn, string NameAr, string CustodianNumber, string CustodianName, decimal Limit, decimal Balance, bool IsActive, DateOnly? LastCount, int NotBooked);

/// <summary>Every float with its balance, and how many vouchers Finance has not booked yet (waiting or refused).</summary>
public sealed record FloatReportDto(string CompanyCode, string Currency, IReadOnlyList<FloatReportRowDto> Floats, decimal Limit, decimal Balance);

public static class Reports
{
    public static SpendingReportDto Spending(string company, string currency, IEnumerable<ExpenseClaim> claims, IReadOnlyDictionary<string, EmployeeCopy> employees, int year)
    {
        var counted = claims.Where(c => c.LedgerDate.Year == year).ToList();
        var categories = counted.SelectMany(c => c.Lines.Select(l => l.CategoryCode)).Distinct().OrderBy(c => c).ToList();
        var months = Enumerable.Range(1, 12).Select(m =>
        {
            var of = counted.Where(c => c.LedgerDate.Month == m).ToList();
            var amounts = categories.Select(code => of.SelectMany(c => c.Lines).Where(l => l.CategoryCode == code).Sum(l => l.Amount)).ToList();
            return new SpendingMonthDto(m, of.Count, amounts, amounts.Sum());
        }).ToList();
        var totals = categories.Select((_, i) => months.Sum(m => m.Amounts[i])).ToList();
        var byEmployee = counted.GroupBy(c => c.EmployeeNumber).OrderBy(g => g.Key)
            .Select(g => new SpendingEmployeeDto(g.Key, employees.TryGetValue(g.Key, out var e) ? $"{e.NameEn} / {e.NameAr}" : g.Key, g.Count(), g.Sum(c => c.Total))).ToList();
        return new SpendingReportDto(company, currency, year, categories, months, totals, byEmployee, counted.Count, totals.Sum());
    }

    public static FloatReportDto FloatBalances(string company, string currency, IEnumerable<PettyCashFloat> floats, IReadOnlyDictionary<string, EmployeeCopy> employees)
    {
        var rows = floats.OrderBy(f => f.Code).Select(f => new FloatReportRowDto(f.Code, f.NameEn, f.NameAr, f.CustodianNumber,
            employees.TryGetValue(f.CustodianNumber, out var e) ? $"{e.NameEn} / {e.NameAr}" : f.CustodianNumber, f.Limit, f.Balance, f.IsActive,
            f.Vouchers.Where(v => v.Kind == VoucherKind.Count).Select(v => (DateOnly?)v.Date).DefaultIfEmpty(null).Max(),
            f.Vouchers.Count(v => v.LedgerStatus is LedgerStatus.Pending or LedgerStatus.Rejected))).ToList();
        return new FloatReportDto(company, currency, rows, rows.Sum(x => x.Limit), rows.Sum(x => x.Balance));
    }

    public static IReadOnlyList<Sheet> SpendingSheets(SpendingReportDto r, bool arabic)
    {
        string T(string en, string ar) => arabic ? ar : en;
        var title = $"{T("Expenses", "المصروفات")} - {r.CompanyCode} - {r.Year} - {r.Currency}";
        var rows = new List<SheetRow> { new([title], true), new([]), new([T("Month", "الشهر"), T("Claims", "المطالبات"), .. r.Categories.Cast<object?>(), T("Total", "الإجمالي")], true) };
        rows.AddRange(r.Months.Select(m => new SheetRow([$"{r.Year}-{m.Month:00}", m.Claims, .. m.Amounts.Cast<object?>(), m.Total])));
        rows.Add(new([T("Total", "الإجمالي"), r.Claims, .. r.CategoryTotals.Cast<object?>(), r.Total], true));
        var people = new List<SheetRow> { new([title], true), new([]), new([T("Employee", "الموظف"), T("Name", "الاسم"), T("Claims", "المطالبات"), T("Total", "الإجمالي")], true) };
        people.AddRange(r.Employees.Select(e => new SheetRow([e.EmployeeNumber, e.EmployeeName, e.Claims, e.Total])));
        people.Add(new([T("Total", "الإجمالي"), null, r.Claims, r.Total], true));
        return [new(T("By category and month", "حسب التصنيف والشهر"), rows), new(T("By employee", "حسب الموظف"), people)];
    }

    public static IReadOnlyList<Sheet> FloatSheets(FloatReportDto r, bool arabic)
    {
        string T(string en, string ar) => arabic ? ar : en;
        var rows = new List<SheetRow>
        {
            new([$"{T("Petty cash floats", "العهد النقدية")} - {r.CompanyCode} - {r.Currency}"], true), new([]),
            new([T("Float", "العهدة"), T("Name", "الاسم"), T("Custodian", "أمين العهدة"), T("Limit", "الحد الأقصى"), T("Balance", "الرصيد"), T("Last count", "آخر جرد"),
                T("Vouchers not booked", "مستندات غير مسجلة"), T("Active", "نشطة")], true)
        };
        rows.AddRange(r.Floats.Select(f => new SheetRow([f.Code, arabic ? f.NameAr : f.NameEn, f.CustodianName, f.Limit, f.Balance, f.LastCount?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), f.NotBooked,
            f.IsActive ? T("Yes", "نعم") : T("No", "لا")])));
        rows.Add(new([T("Total", "الإجمالي"), null, null, r.Limit, r.Balance, null, null, null], true));
        return [new(T("Petty cash floats", "العهد النقدية"), rows)];
    }
}

internal static class ReportKeys
{
    public static ValidationError? Check(int year) => year is < 2000 or > 2100 ? new ValidationError("year", "The year is between 2000 and 2100.") : null;
}

public sealed record GetSpendingQuery(string Company, int Year) : IQuery<Result<SpendingReportDto>>;

public sealed class GetSpendingHandler(IReadRepository<ExpenseClaim> claims, IReadRepository<EmployeeCopy> employees, CompanyDirectory companies) : IQueryHandler<GetSpendingQuery, Result<SpendingReportDto>>
{
    public async ValueTask<Result<SpendingReportDto>> Handle(GetSpendingQuery query, CancellationToken ct)
    {
        if (ReportKeys.Check(query.Year) is { } problem) return Result<SpendingReportDto>.Invalid(problem);
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, SpendingReportDto>();
        var code = company.Value.Code;
        var people = (await employees.ListAsync(new EmployeeCopiesSpec(code, null, 10_000), ct)).ToDictionary(e => e.Number);
        return Reports.Spending(code, company.Value.BaseCurrency, await claims.ListAsync(new ApprovedClaimsOfYearSpec(code, query.Year), ct), people, query.Year);
    }
}

public sealed record ExportSpendingQuery(string Company, int Year, bool Arabic) : IQuery<Result<ExportDto>>;

public sealed class ExportSpendingHandler(ISender sender) : IQueryHandler<ExportSpendingQuery, Result<ExportDto>>
{
    public async ValueTask<Result<ExportDto>> Handle(ExportSpendingQuery query, CancellationToken ct)
    {
        var report = await sender.Send(new GetSpendingQuery(query.Company, query.Year), ct);
        if (!report.IsSuccess) return report.As<SpendingReportDto, ExportDto>();
        var r = report.Value;
        return new ExportDto($"expenses-{r.CompanyCode}-{r.Year}.xlsx", WorkbookWriter.Write(Reports.SpendingSheets(r, query.Arabic), query.Arabic));
    }
}

public sealed record GetFloatReportQuery(string Company) : IQuery<Result<FloatReportDto>>;

public sealed class GetFloatReportHandler(IReadRepository<PettyCashFloat> floats, IReadRepository<EmployeeCopy> employees, CompanyDirectory companies) : IQueryHandler<GetFloatReportQuery, Result<FloatReportDto>>
{
    public async ValueTask<Result<FloatReportDto>> Handle(GetFloatReportQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, FloatReportDto>();
        var code = company.Value.Code;
        var people = (await employees.ListAsync(new EmployeeCopiesSpec(code, null, 10_000), ct)).ToDictionary(e => e.Number);
        return Reports.FloatBalances(code, company.Value.BaseCurrency, await floats.ListAsync(new FloatsWithVouchersOfCompanySpec(code), ct), people);
    }
}

public sealed record ExportFloatReportQuery(string Company, bool Arabic) : IQuery<Result<ExportDto>>;

public sealed class ExportFloatReportHandler(ISender sender) : IQueryHandler<ExportFloatReportQuery, Result<ExportDto>>
{
    public async ValueTask<Result<ExportDto>> Handle(ExportFloatReportQuery query, CancellationToken ct)
    {
        var report = await sender.Send(new GetFloatReportQuery(query.Company), ct);
        if (!report.IsSuccess) return report.As<FloatReportDto, ExportDto>();
        var r = report.Value;
        return new ExportDto($"petty-cash-{r.CompanyCode}.xlsx", WorkbookWriter.Write(Reports.FloatSheets(r, query.Arabic), query.Arabic));
    }
}
