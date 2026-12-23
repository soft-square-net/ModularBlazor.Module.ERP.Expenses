using ModularBlazor.Module.ERP.Expenses.Core.CategoryAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.ClaimAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.PettyCashAggregate;
using ModularBlazor.Module.ERP.Expenses.UseCases.Reports;

namespace ModularBlazor.Module.ERP.Expenses.UnitTests;

public sealed class ReportRules
{
    private static readonly List<ExpenseCategory> Categories =
    [
        ExpenseCategory.Create("HQ", "TRAVEL", new("Travel", "سفر", false, true)),
        ExpenseCategory.Create("HQ", "MEALS", new("Meals", "وجبات", false, false))
    ];

    private static readonly Dictionary<string, EmployeeCopy> People = new() { ["E-001"] = EmployeeCopy.Create("HQ", "E-001", "Sara Ali", "سارة علي", "active", null, 1) };

    private static ExpenseClaim Approved(string employee, int month, params (string Category, decimal Amount)[] lines)
    {
        var at = new DateTimeOffset(2027, month, 10, 9, 0, 0, TimeSpan.Zero);
        var claim = ExpenseClaim.Create("HQ", employee, "EGP", "Trip", "ann", at);
        claim.Edit("Trip", [.. lines.Select(l => new ClaimLineDetails(new DateOnly(2027, month, 9), l.Category, null, l.Amount, 0m, null))], Categories, new DateOnly(2027, month, 10));
        claim.Submit("ann", at);
        claim.Approve("bob", at);
        return claim;
    }

    [Fact]
    public void SpendingAddsApprovedClaimsByMonthCategoryAndEmployee()
    {
        var claims = new[] { Approved("E-001", 1, ("TRAVEL", 100m), ("MEALS", 40m)), Approved("E-001", 3, ("TRAVEL", 60m)), Approved("E-002", 3, ("MEALS", 25m)) };

        var report = Reports.Spending("HQ", "EGP", claims, People, 2027);

        report.Categories.ShouldBe(["MEALS", "TRAVEL"]);
        report.Months.Select(m => (m.Month, m.Claims, m.Total)).Where(m => m.Claims > 0).ToArray().ShouldBe([(1, 1, 140m), (3, 2, 85m)]);
        report.Months[2].Amounts.ShouldBe([25m, 60m]);
        report.CategoryTotals.ShouldBe([65m, 160m]);
        (report.Claims, report.Total).ShouldBe((3, 225m));
        report.Employees.Select(e => (e.EmployeeNumber, e.EmployeeName, e.Claims, e.Total)).ToArray().ShouldBe([("E-001", "Sara Ali / سارة علي", 2, 200m), ("E-002", "E-002", 1, 25m)]);
    }

    [Fact]
    public void AClaimOfAnotherYearIsNotCounted() =>
        Reports.Spending("HQ", "EGP", [Approved("E-001", 5, ("TRAVEL", 10m))], People, 2026).Claims.ShouldBe(0);

    [Fact]
    public void TheSpendingWorkbookHasTwoSheetsInTheChosenLanguage()
    {
        var report = Reports.Spending("HQ", "EGP", [Approved("E-001", 1, ("TRAVEL", 100m))], People, 2027);

        Reports.SpendingSheets(report, false).Select(s => s.Name).ShouldBe(["By category and month", "By employee"]);
        Reports.SpendingSheets(report, true).Select(s => s.Name).ShouldBe(["حسب التصنيف والشهر", "حسب الموظف"]);
        var bytes = WorkbookWriter.Write(Reports.SpendingSheets(report, false), false);
        (bytes[0], bytes[1]).ShouldBe(((byte)'P', (byte)'K'));
    }

    [Fact]
    public void FloatBalancesShowTheLatestCountAndVouchersNotBooked()
    {
        var today = new DateOnly(2027, 3, 15);
        var now = new DateTimeOffset(2027, 3, 15, 9, 0, 0, TimeSpan.Zero);
        var item = PettyCashFloat.Create("HQ", "CASH-1", "EGP", new("Main safe", "الخزينة", "E-001", 1_000m));
        var put = item.Replenish(500m, today, "bank", null, today, "ann", now);
        item.Count(480m, today, today, "ann", now);
        item.VoucherBooked(put.Number, 1, "JE-1");

        var report = Reports.FloatBalances("HQ", "EGP", [item], People);

        var row = report.Floats.ShouldHaveSingleItem();
        (row.Balance, row.LastCount, row.NotBooked, row.CustodianName).ShouldBe((480m, today, 1, "Sara Ali / سارة علي"));
        (report.Limit, report.Balance).ShouldBe((1_000m, 480m));
        Reports.FloatSheets(report, true).ShouldHaveSingleItem().Name.ShouldBe("العهد النقدية");
    }
}
