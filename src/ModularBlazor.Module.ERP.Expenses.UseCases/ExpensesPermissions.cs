namespace ModularBlazor.Module.ERP.Expenses.UseCases;

public static class ExpensesPermissions
{
    public const string Read = "erp-expenses.read";
    public const string CategoriesWrite = "erp-expenses.categories.write";
    public const string ClaimsRead = "erp-expenses.claims.read";
    public const string ClaimsWrite = "erp-expenses.claims.write";
    public const string ClaimsApprove = "erp-expenses.claims.approve";

    /// <summary>Declared from X0 so grants can be given early; nothing uses it until X4.</summary>
    public const string Export = "erp-expenses.export";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(Read, "View expense claims, petty cash and their reports for the companies the user may see"),
        new(CategoriesWrite, "Add and change expense categories"),
        new(ClaimsRead, "View expense claims and categories"),
        new(ClaimsWrite, "Write, change, submit and delete expense claims"),
        new(ClaimsApprove, "Approve or reject a submitted claim (not the person who submitted it)"),
        new(Export, "Download expense reports as Excel files (nothing offers it before X4)")
    ];
}
