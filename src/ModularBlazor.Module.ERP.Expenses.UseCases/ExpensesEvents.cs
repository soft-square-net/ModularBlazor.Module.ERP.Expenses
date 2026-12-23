namespace ModularBlazor.Module.ERP.Expenses.UseCases;

/// <summary>The events this module reads. Slice X2 adds the ones it publishes (posting requests to Finance).</summary>
public static class ExpensesEvents
{
    /// <summary>MasterData's companies, to keep this module's copies.</summary>
    public const string CompanyChanged = "erp-masterdata.company-changed.v1";

    /// <summary>HR's employees, to keep the copy a claim is made for.</summary>
    public const string EmployeeChanged = "erp-hr.employee-changed.v1";

    /// <summary>The patterns this module handles (the manifest's <c>Subscriptions</c>).</summary>
    public static IReadOnlyList<string> Subscriptions { get; } = [CompanyChanged, EmployeeChanged];
}
