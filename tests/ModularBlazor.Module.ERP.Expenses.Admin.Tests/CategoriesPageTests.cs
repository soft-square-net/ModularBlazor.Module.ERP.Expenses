using ModularBlazor.Module.ERP.Expenses.Admin.Pages;

namespace ModularBlazor.Module.ERP.Expenses.Admin.Tests;

public sealed class CategoriesPageTests : ExpensesTestContext
{
    private IRenderedComponent<Categories> Render()
    {
        var page = Render<Categories>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-expenses/categories/HQ")));
        return page;
    }

    [Fact]
    public void ItReadsTheCategoriesOfTheFirstCompany()
    {
        var page = Render();

        page.FindAll("#rp-company option").Select(o => o.GetAttribute("value")).ShouldBe(["HQ"]);
        page.FindAll("#rp-c-form").Count.ShouldBe(0);
    }

    [Fact]
    public void SavingANewCategoryPostsItsCodeAndFlags()
    {
        Api.Answers["POST /api/erp-expenses/categories/HQ"] = """
            { "companyCode": "HQ", "code": "OFFICE", "nameEn": "Office", "nameAr": "مكتب", "receiptRequired": true, "vatReclaimable": true, "isActive": true, "version": 0 }
            """;
        var page = Render();

        page.Find("#rp-c-new").Click();
        page.Find("#rp-c-code").Change("office");
        page.Find("#rp-c-en").Change("Office");
        page.Find("#rp-c-receipt").Change(true);
        page.Find("#rp-c-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-expenses/categories/HQ")));
        var body = Api.Bodies["POST /api/erp-expenses/categories/HQ"];
        body.ShouldContain("\"code\":\"office\"");
        body.ShouldContain("\"receiptRequired\":true");
    }
}
