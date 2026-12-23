using ModularBlazor.Module.ERP.Expenses.Admin.Pages;

namespace ModularBlazor.Module.ERP.Expenses.Admin.Tests;

public sealed class PettyCashPageTests : ExpensesTestContext
{
    private IRenderedComponent<PettyCash> Render()
    {
        var page = Render<PettyCash>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-expenses/petty/HQ")));
        return page;
    }

    private IRenderedComponent<PettyCash> RenderWithOpenFloat()
    {
        var page = Render();
        page.InvokeAsync(() => page.Instance.GetType().GetMethod("OpenAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(page.Instance, ["CASH-1"]));
        page.WaitForAssertion(() => page.Find("#rp-float-card"));
        return page;
    }

    [Fact]
    public void ItReadsTheFloatsOfTheFirstCompanyAndOpensNoneYet()
    {
        var page = Render();

        page.FindAll("#rp-company option").Select(o => o.GetAttribute("value")).ShouldBe(["HQ"]);
        page.FindAll("#rp-float-card").Count.ShouldBe(0);
    }

    [Fact]
    public void AnOpenFloatShowsItsBalanceAndVouchersAndTheFormsToMoveCash()
    {
        var page = RenderWithOpenFloat();

        page.Find("#rp-balance").TextContent.ShouldContain("600.00");
        page.FindAll("#rp-vouchers tbody tr").Count.ShouldBe(1);
        page.Find("#rp-vouchers").TextContent.ShouldContain("Booked in Finance JE-1");
        new[] { "#rp-spend-form", "#rp-put-form", "#rp-count-form" }.ShouldAllBe(id => page.FindAll(id).Count == 1);
        page.FindAll(".rp-resend").Count.ShouldBe(0);
    }

    [Fact]
    public void SpendingPostsTheVersionAndTheFieldsAndShowsTheNewBalance()
    {
        var page = RenderWithOpenFloat();

        page.Find("#rp-spend-category").Change("TRAVEL");
        page.Find("#rp-spend-amount").Change("114");
        page.Find("#rp-spend-vat").Change("14");
        page.Find("#rp-spend-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-expenses/petty/HQ/CASH-1/spend")));
        var body = Api.Bodies["POST /api/erp-expenses/petty/HQ/CASH-1/spend"];
        body.ShouldContain("\"version\":3");
        body.ShouldContain("\"categoryCode\":\"TRAVEL\"");
        body.ShouldContain("\"amount\":114");
        page.WaitForAssertion(() => page.Find("#rp-balance").TextContent.ShouldContain("486.00"));
    }

    [Fact]
    public void PuttingMoneyInWithNoAmountAsksForTheLimitAndCountingPostsTheCash()
    {
        var page = RenderWithOpenFloat();

        page.Find("#rp-put-from").Change("bank");
        page.Find("#rp-put-form").Submit();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-expenses/petty/HQ/CASH-1/replenish")));
        var put = Api.Bodies["POST /api/erp-expenses/petty/HQ/CASH-1/replenish"];
        put.ShouldContain("\"paidFrom\":\"bank\"");
        put.ShouldNotContain("\"amount\":1");

        page.Find("#rp-count-amount").Change("590");
        page.Find("#rp-count-form").Submit();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-expenses/petty/HQ/CASH-1/count")));
        Api.Bodies["POST /api/erp-expenses/petty/HQ/CASH-1/count"].ShouldContain("\"counted\":590");
    }
}
