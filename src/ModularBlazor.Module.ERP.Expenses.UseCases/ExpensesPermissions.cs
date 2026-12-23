namespace ModularBlazor.Module.ERP.Expenses.UseCases;

public static class ExpensesPermissions
{
    public const string Read = "erp-expenses.read";

    /// <summary>Declared from X0 so grants can be given early; nothing uses it until X4.</summary>
    public const string Export = "erp-expenses.export";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(Read, "View expense claims, petty cash and their reports for the companies the user may see"),
        new(Export, "Download expense reports as Excel files (nothing offers it before X4)")
    ];
}
