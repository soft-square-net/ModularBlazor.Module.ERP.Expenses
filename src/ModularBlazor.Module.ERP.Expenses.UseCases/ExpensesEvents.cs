namespace ModularBlazor.Module.ERP.Expenses.UseCases;

/// <summary>The events this module reads. It publishes posting requests to Finance (X2).</summary>
public static class ExpensesEvents
{
    /// <summary>MasterData's companies, to keep this module's copies.</summary>
    public const string CompanyChanged = "erp-masterdata.company-changed.v1";

    /// <summary>HR's employees, to keep the copy a claim is made for.</summary>
    public const string EmployeeChanged = "erp-hr.employee-changed.v1";

    /// <summary>What this module asks Finance to book: an approved claim, and its payment, as amounts by role, never accounts.</summary>
    public const string PostingRequested = "erp-expenses.posting-requested.v1";

    /// <summary>A claim Finance booked, totalled per category, for Reporting's dashboard. Never a line's own figures.</summary>
    public const string ClaimPosted = "erp-expenses.claim-posted.v1";

    /// <summary>Finance's answers to this module's posting requests; the module's id is on the document of each.</summary>
    public const string EntryPosted = "erp-finance.entry-posted.v1";
    public const string PostingRejected = "erp-finance.posting-rejected.v1";

    /// <summary>The patterns this module handles (the manifest's <c>Subscriptions</c>).</summary>
    public static IReadOnlyList<string> Subscriptions { get; } = [CompanyChanged, EmployeeChanged, EntryPosted, PostingRejected];
}
