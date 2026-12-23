using ModularBlazor.Module.ERP.Expenses.UseCases;

namespace ModularBlazor.Module.ERP.Expenses.UnitTests;

public sealed class PermissionsAndEvents
{
    [Fact]
    public void ThePermissionsAreReadAndExportUnderThePrefix()
    {
        ExpensesPermissions.All.Select(p => p.Name).ShouldBe(["erp-expenses.read", "erp-expenses.export"]);
    }

    [Fact]
    public void TheCompanyAndEmployeeEventsAreReadSoFar() =>
        ExpensesEvents.Subscriptions.ShouldBe(["erp-masterdata.company-changed.v1", "erp-hr.employee-changed.v1"]);
}
