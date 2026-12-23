using ModularBlazor.Module.ERP.Expenses.UseCases;

namespace ModularBlazor.Module.ERP.Expenses.UnitTests;

public sealed class PermissionsAndEvents
{
    [Fact]
    public void ThePermissionsAreUnderThePrefixAndTheApprovalIsApartFromWriting()
    {
        ExpensesPermissions.All.Select(p => p.Name).ShouldBe(
            ["erp-expenses.read", "erp-expenses.categories.write", "erp-expenses.claims.read", "erp-expenses.claims.write", "erp-expenses.claims.approve", "erp-expenses.export"]);
        ExpensesPermissions.All.ShouldAllBe(p => p.Name.StartsWith("erp-expenses."));
    }

    [Fact]
    public void TheCompanyAndEmployeeEventsAreReadSoFar() =>
        ExpensesEvents.Subscriptions.ShouldBe(["erp-masterdata.company-changed.v1", "erp-hr.employee-changed.v1"]);
}
