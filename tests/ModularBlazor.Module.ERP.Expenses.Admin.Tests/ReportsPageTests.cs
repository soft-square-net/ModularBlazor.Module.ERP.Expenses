using ModularBlazor.Module.ERP.Expenses.Admin.Pages;

namespace ModularBlazor.Module.ERP.Expenses.Admin.Tests;

public sealed class ReportsPageTests : ExpensesTestContext
{
    private IRenderedComponent<Reports> Render()
    {
        var page = Render<Reports>();
        page.WaitForAssertion(() => page.Find("#rp-spending"));
        return page;
    }

    [Fact]
    public void ItShowsTheSpendingOfTheYearByMonthCategoryAndEmployee()
    {
        var page = Render();

        Api.Calls.ShouldContain(("GET", "/api/erp-expenses/reports/HQ/spending"));
        page.FindAll("#rp-spending thead th").Select(h => h.TextContent.Trim()).ShouldBe(["Month", "Claims", "MEALS", "TRAVEL", "Total"]);
        page.Find("#rp-spending-total").TextContent.ShouldBe("140.00");
        page.FindAll("#rp-spending tbody tr[data-month='2'].rp-inactive").Count.ShouldBe(1);
        page.Find("#rp-employees tr[data-employee='E-001']").TextContent.ShouldContain("Sara Ali");
    }

    [Fact]
    public void ItShowsTheFloatsWithTheirBalanceAndTheVouchersNotBooked()
    {
        var page = Render();

        var row = page.Find("#rp-floats-report tr[data-float='CASH-1']");
        row.TextContent.ShouldContain("600.00");
        row.TextContent.ShouldContain("2");
        page.Find("#rp-floats-balance").TextContent.ShouldBe("600.00");
    }

    [Fact]
    public void ExportingOffersTheWorkbookAsADownload()
    {
        var page = Render();

        page.Find("#rp-spending-card .rp-export-button").Click();

        page.WaitForAssertion(() => page.Find("#rp-spending-card a.rp-download").GetAttribute("download").ShouldBe("expenses-HQ-2027.xlsx"));
        Api.Calls.ShouldContain(("GET", "/api/erp-expenses/reports/HQ/spending/export"));
    }
}
