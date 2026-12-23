using ModularBlazor.Module.ERP.Expenses.Admin.Pages;

namespace ModularBlazor.Module.ERP.Expenses.Admin.Tests;

public sealed class ClaimsPageTests : ExpensesTestContext
{
    private IRenderedComponent<Claims> Render()
    {
        var page = Render<Claims>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-expenses/claims/HQ")));
        page.WaitForAssertion(() => page.Find("#rp-count"));
        return page;
    }

    [Fact]
    public void ItListsTheClaimsOfTheFirstCompanyAndCountsThem()
    {
        var page = Render();

        page.Find("#rp-count").TextContent.ShouldContain("1");
        page.FindAll("#rp-company option").Select(o => o.GetAttribute("value")).ShouldBe(["HQ"]);
        page.FindAll("#rp-f-status option").Select(o => o.GetAttribute("value")).ShouldBe(["", "draft", "submitted", "approved", "rejected"]);
    }

    [Fact]
    public void ANewClaimOffersOnlyEmployeesWhoHaveNotLeftAndOneEmptyLine()
    {
        var page = Render();

        page.Find("#rp-new").Click();
        page.WaitForAssertion(() => page.Find("#rp-claim-form"));

        page.FindAll("#rp-c-employee option").Select(o => o.GetAttribute("value")).ShouldBe(["", "E-001"]);
        page.FindAll(".rp-form-line").Count.ShouldBe(1);
        page.FindAll(".rp-l-category option").Select(o => o.GetAttribute("value")).ShouldBe(["", "TRAVEL", "MEALS"]);
    }

    [Fact]
    public void ALineIsAddedAndRemoved()
    {
        var page = Render();
        page.Find("#rp-new").Click();
        page.WaitForAssertion(() => page.Find("#rp-claim-form"));

        page.Find("#rp-add-line").Click();
        page.FindAll(".rp-form-line").Count.ShouldBe(2);
        page.FindAll(".rp-l-remove")[0].Click();

        page.FindAll(".rp-form-line").Count.ShouldBe(1);
    }

    [Fact]
    public void SavingANewClaimPostsItsEmployeePurposeAndLines()
    {
        var page = Render();
        page.Find("#rp-new").Click();
        page.WaitForAssertion(() => page.Find("#rp-claim-form"));

        page.Find("#rp-c-employee").Change("E-001");
        page.Find("#rp-c-purpose").Change("Cairo trip");
        page.Find(".rp-l-category").Change("TRAVEL");
        page.Find(".rp-l-amount").Change("100");
        page.Find("#rp-claim-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-expenses/claims/HQ")));
        var body = Api.Bodies["POST /api/erp-expenses/claims/HQ"];
        body.ShouldContain("\"employeeNumber\":\"E-001\"");
        body.ShouldContain("\"purpose\":\"Cairo trip\"");
        body.ShouldContain("\"categoryCode\":\"TRAVEL\"");
        page.WaitForAssertion(() => page.Find("#rp-claim-status").TextContent.ShouldBe("Draft"));
        page.Find("#rp-claim-total").TextContent.ShouldContain("100.00");
    }

    [Fact]
    public void ADraftCanBeSubmittedAndThenOnlyASecondPersonDecides()
    {
        var page = Render();
        page.Find("#rp-new").Click();
        page.WaitForAssertion(() => page.Find("#rp-claim-form"));
        page.Find("#rp-c-employee").Change("E-001");
        page.Find("#rp-c-purpose").Change("Cairo trip");
        page.Find(".rp-l-category").Change("TRAVEL");
        page.Find(".rp-l-amount").Change("100");
        page.Find("#rp-claim-form").Submit();
        page.WaitForAssertion(() => page.Find("#rp-submit"));

        page.Find("#rp-submit").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-expenses/claims/HQ/7/submit")));
        page.WaitForAssertion(() => page.Find("#rp-claim-status").TextContent.ShouldBe("Submitted"));
        page.FindAll("#rp-approve").Count.ShouldBe(0); // the fake says the signed-in user submitted it
    }

    [Fact]
    public void ASubmittedClaimShowsApproveAndRejectToAnotherPerson()
    {
                var page = Render();
        page.Find("#rp-new").Click();
        page.WaitForAssertion(() => page.Find("#rp-claim-form"));
        page.Find("#rp-c-employee").Change("E-001");
        page.Find("#rp-c-purpose").Change("Cairo trip");
        page.Find(".rp-l-category").Change("TRAVEL");
        page.Find(".rp-l-amount").Change("100");
        Api.Answers["POST /api/erp-expenses/claims/HQ"] = FakeApi.Claim("submitted", canDecide: true);
        page.Find("#rp-claim-form").Submit();

        page.WaitForAssertion(() => page.Find("#rp-approve"));
        page.Find("#rp-reject").Click();

        page.Find("#rp-reject-reason").ShouldNotBeNull();
    }
}
