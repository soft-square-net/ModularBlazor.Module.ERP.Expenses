namespace ModularBlazor.Module.ERP.Expenses.UseCases;

/// <summary>Module settings (section <c>Expenses</c>; defaults in the manifest, changed on the Host Modules page).</summary>
public sealed class ExpensesOptions
{
    /// <summary>The gateway's address, to ask MasterData about a company this module has no copy of yet.</summary>
    public string ApiBaseUrl { get; set; } = "";
}
