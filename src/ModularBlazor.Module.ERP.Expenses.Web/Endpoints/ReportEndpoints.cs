using ModularBlazor.Module.ERP.Expenses.UseCases.Reports;

namespace ModularBlazor.Module.ERP.Expenses.Web.Endpoints;

/// <summary>Spending by category, month and employee, and the petty cash balances; each also as an Excel file. A replay sends the booked claims to Reporting again.</summary>
public static class ReportEndpoints
{
    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}/spending", SpendingAsync).RequirePermission(ExpensesPermissions.ClaimsRead).WithName("Expenses_GetSpending");
        group.MapGet("/{company}/spending/export", ExportSpendingAsync).RequirePermission(ExpensesPermissions.Export).WithName("Expenses_ExportSpending");
        group.MapGet("/{company}/floats", FloatsAsync).RequirePermission(ExpensesPermissions.PettyRead).WithName("Expenses_GetFloatReport");
        group.MapGet("/{company}/floats/export", ExportFloatsAsync).RequirePermission(ExpensesPermissions.Export).WithName("Expenses_ExportFloatReport");
        group.MapPost("/{company}/replay", ReplayAsync).RequirePermission(ExpensesPermissions.Replay).WithName("Expenses_Replay");
    }

    private static async Task<Results<Ok<SpendingReportDto>, ProblemHttpResult>> SpendingAsync(string company, int year, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetSpendingQuery(company, year), ct)).ToOkResult();

    private static async Task<Results<Ok<ExportDto>, ProblemHttpResult>> ExportSpendingAsync(string company, int year, ISender sender, CancellationToken ct, bool arabic = false) =>
        (await sender.Send(new ExportSpendingQuery(company, year, arabic), ct)).ToOkResult();

    private static async Task<Results<Ok<FloatReportDto>, ProblemHttpResult>> FloatsAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetFloatReportQuery(company), ct)).ToOkResult();

    private static async Task<Results<Ok<ExportDto>, ProblemHttpResult>> ExportFloatsAsync(string company, ISender sender, CancellationToken ct, bool arabic = false) =>
        (await sender.Send(new ExportFloatReportQuery(company, arabic), ct)).ToOkResult();

    private static async Task<Results<Ok<ReplayDto>, ProblemHttpResult>> ReplayAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ReplayCommand(company), ct)).ToOkResult();
}
