namespace ModularBlazor.Module.ERP.Expenses.UseCases;

public static class ExpensesPermissions
{
    public const string Read = "erp-expenses.read";
    public const string CategoriesWrite = "erp-expenses.categories.write";
    public const string ClaimsRead = "erp-expenses.claims.read";
    public const string ClaimsWrite = "erp-expenses.claims.write";
    public const string ClaimsApprove = "erp-expenses.claims.approve";
    public const string ClaimsPost = "erp-expenses.claims.post";
    public const string ClaimsPay = "erp-expenses.claims.pay";
    public const string PettyRead = "erp-expenses.petty.read";
    public const string PettyWrite = "erp-expenses.petty.write";
    public const string PettySpend = "erp-expenses.petty.spend";
    public const string PettyReplenish = "erp-expenses.petty.replenish";

    public const string Export = "erp-expenses.export";

    /// <summary>Sends the booked claims' events again, for a module that joined later (Reporting).</summary>
    public const string Replay = "erp-expenses.replay";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(Read, "View expense claims, petty cash and their reports for the companies the user may see"),
        new(CategoriesWrite, "Add and change expense categories"),
        new(ClaimsRead, "View expense claims and categories"),
        new(ClaimsWrite, "Write, change, submit and delete expense claims"),
        new(ClaimsApprove, "Approve or reject a submitted claim (not the person who submitted it)"),
        new(ClaimsPost, "Send an approved claim to Finance to be booked"),
        new(ClaimsPay, "Record the payment of a booked claim to the employee and send it to Finance"),
        new(PettyRead, "View petty cash floats and their vouchers"),
        new(PettyWrite, "Add and change petty cash floats: custodian and limit"),
        new(PettySpend, "Record spending out of a float and the count of its cash"),
        new(PettyReplenish, "Put money into a float and send a refused voucher to Finance again"),
        new(Export, "Download expense reports as Excel files"),
        new(Replay, "Send the booked claims to Reporting again")
    ];
}
