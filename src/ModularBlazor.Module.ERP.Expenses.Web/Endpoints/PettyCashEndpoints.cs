using ModularBlazor.Module.ERP.Expenses.UseCases.PettyCash;

namespace ModularBlazor.Module.ERP.Expenses.Web.Endpoints;

/// <summary>A company's petty cash floats: the custodian's limit, and what is spent, put in and counted.</summary>
public static class PettyCashEndpoints
{
    public sealed record NewFloat(string Code, FloatInput Input);
    public sealed record FloatEdit(int Version, FloatInput Input, bool IsActive);

    /// <param name="Version">The float's version, as the page showed it.</param>
    public sealed record SpendBody(int Version, SpendInput Input);

    public sealed record ReplenishBody(int Version, ReplenishInput Input);
    public sealed record CountBody(int Version, CountInput Input);
    public sealed record VersionBody(int Version);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", ListAsync).RequirePermission(ExpensesPermissions.PettyRead).WithName("Expenses_ListFloats");
        group.MapGet("/{company}/{code}", GetAsync).RequirePermission(ExpensesPermissions.PettyRead).WithName("Expenses_GetFloat");
        group.MapPost("/{company}", CreateAsync).RequirePermission(ExpensesPermissions.PettyWrite).WithName("Expenses_CreateFloat");
        group.MapPut("/{company}/{code}", UpdateAsync).RequirePermission(ExpensesPermissions.PettyWrite).WithName("Expenses_UpdateFloat");
        group.MapPost("/{company}/{code}/spend", SpendAsync).RequirePermission(ExpensesPermissions.PettySpend).WithName("Expenses_SpendFromFloat");
        group.MapPost("/{company}/{code}/count", CountAsync).RequirePermission(ExpensesPermissions.PettySpend).WithName("Expenses_CountFloat");
        group.MapPost("/{company}/{code}/replenish", ReplenishAsync).RequirePermission(ExpensesPermissions.PettyReplenish).WithName("Expenses_ReplenishFloat");
        group.MapPost("/{company}/{code}/vouchers/{number:int}/resend", ResendAsync).RequirePermission(ExpensesPermissions.PettyReplenish).WithName("Expenses_ResendVoucher");
    }

    private static async Task<Results<Ok<IReadOnlyList<FloatSummaryDto>>, ProblemHttpResult>> ListAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListFloatsQuery(company), ct)).ToOkResult();

    private static async Task<Results<Ok<FloatDto>, ProblemHttpResult>> GetAsync(string company, string code, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetFloatQuery(company, code), ct)).ToOkResult();

    private static async Task<Results<Created<FloatDto>, ProblemHttpResult>> CreateAsync(string company, NewFloat b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateFloatCommand(company, b.Code, b.Input), ct)).ToCreatedResult(f => $"petty/{f.CompanyCode}/{f.Code}");

    private static async Task<Results<Ok<FloatDto>, ProblemHttpResult>> UpdateAsync(string company, string code, FloatEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateFloatCommand(company, code, b.Version, b.Input, b.IsActive), ct)).ToOkResult();

    private static async Task<Results<Ok<FloatDto>, ProblemHttpResult>> SpendAsync(string company, string code, SpendBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveFloatCommand(company, code, b.Version, VoucherAction.Spend, Spend: b.Input), ct)).ToOkResult();

    private static async Task<Results<Ok<FloatDto>, ProblemHttpResult>> CountAsync(string company, string code, CountBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveFloatCommand(company, code, b.Version, VoucherAction.Count, Count: b.Input), ct)).ToOkResult();

    private static async Task<Results<Ok<FloatDto>, ProblemHttpResult>> ReplenishAsync(string company, string code, ReplenishBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveFloatCommand(company, code, b.Version, VoucherAction.Replenish, Replenish: b.Input), ct)).ToOkResult();

    private static async Task<Results<Ok<FloatDto>, ProblemHttpResult>> ResendAsync(string company, string code, int number, VersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveFloatCommand(company, code, b.Version, VoucherAction.Resend, VoucherNumber: number), ct)).ToOkResult();
}
