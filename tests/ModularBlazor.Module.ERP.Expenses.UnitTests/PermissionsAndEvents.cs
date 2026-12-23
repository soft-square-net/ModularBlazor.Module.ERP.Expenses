using ModularBlazor.Module.ERP.Expenses.UseCases;

namespace ModularBlazor.Module.ERP.Expenses.UnitTests;

public sealed class PermissionsAndEvents
{
    [Fact]
    public void ThePermissionsAreUnderThePrefixAndTheApprovalIsApartFromWriting()
    {
        ExpensesPermissions.All.Select(p => p.Name).ShouldBe(
            ["erp-expenses.read", "erp-expenses.categories.write", "erp-expenses.claims.read", "erp-expenses.claims.write", "erp-expenses.claims.approve", "erp-expenses.claims.post", "erp-expenses.claims.pay", "erp-expenses.petty.read", "erp-expenses.petty.write", "erp-expenses.petty.spend", "erp-expenses.petty.replenish", "erp-expenses.export", "erp-expenses.replay"]);
        ExpensesPermissions.All.ShouldAllBe(p => p.Name.StartsWith("erp-expenses."));
    }

    [Fact]
    public void TheCompanyEmployeeAndFinanceAnswerEventsAreRead() =>
        ExpensesEvents.Subscriptions.ShouldBe(["erp-masterdata.company-changed.v1", "erp-hr.employee-changed.v1", "erp-finance.entry-posted.v1", "erp-finance.posting-rejected.v1"]);
}
