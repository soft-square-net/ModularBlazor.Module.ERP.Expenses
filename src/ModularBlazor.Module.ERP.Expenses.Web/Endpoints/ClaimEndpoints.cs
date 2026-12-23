using ModularBlazor.Module.ERP.Expenses.UseCases.Claims;
using ModularBlazor.Module.ERP.Expenses.UseCases.Ledger;

namespace ModularBlazor.Module.ERP.Expenses.Web.Endpoints;

/// <summary>A company's expense claims: write, submit, approve or reject.</summary>
public static class ClaimEndpoints
{
    public sealed record NewClaim(string EmployeeNumber, ClaimInput Input);
    public sealed record ClaimEdit(int Version, ClaimInput Input);

    /// <param name="Version">The claim's version, as the page showed it.</param>
    public sealed record VersionBody(int Version);

    public sealed record RejectBody(int Version, string? Reason);

    /// <param name="PaidOn">The day the money was paid out.</param>
    /// <param name="PaidFrom">"cash" or "bank".</param>
    public sealed record PayBody(int Version, DateOnly PaidOn, string? PaidFrom, string? Reference);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", ListAsync).RequirePermission(ExpensesPermissions.ClaimsRead).WithName("Expenses_ListClaims");
        group.MapGet("/{company}/{id:int}", GetAsync).RequirePermission(ExpensesPermissions.ClaimsRead).WithName("Expenses_GetClaim");
        group.MapPost("/{company}", CreateAsync).RequirePermission(ExpensesPermissions.ClaimsWrite).WithName("Expenses_CreateClaim");
        group.MapPut("/{company}/{id:int}", UpdateAsync).RequirePermission(ExpensesPermissions.ClaimsWrite).WithName("Expenses_UpdateClaim");
        group.MapDelete("/{company}/{id:int}", DeleteAsync).RequirePermission(ExpensesPermissions.ClaimsWrite).WithName("Expenses_DeleteClaim");
        group.MapPost("/{company}/{id:int}/submit", SubmitAsync).RequirePermission(ExpensesPermissions.ClaimsWrite).WithName("Expenses_SubmitClaim");
        group.MapPost("/{company}/{id:int}/reopen", ReopenAsync).RequirePermission(ExpensesPermissions.ClaimsWrite).WithName("Expenses_ReopenClaim");
        group.MapPost("/{company}/{id:int}/approve", ApproveAsync).RequirePermission(ExpensesPermissions.ClaimsApprove).WithName("Expenses_ApproveClaim");
        group.MapPost("/{company}/{id:int}/post", PostAsync).RequirePermission(ExpensesPermissions.ClaimsPost).WithName("Expenses_PostClaim");
        group.MapPost("/{company}/{id:int}/pay", PayAsync).RequirePermission(ExpensesPermissions.ClaimsPay).WithName("Expenses_PayClaim");
        group.MapPost("/{company}/{id:int}/reject", RejectAsync).RequirePermission(ExpensesPermissions.ClaimsApprove).WithName("Expenses_RejectClaim");
    }

    private static async Task<Results<Ok<PagedClaimsDto>, ProblemHttpResult>> ListAsync(string company, string? status, string? employee, bool? mine, int? skip, int? take, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListClaimsQuery(company, status, employee, mine ?? false, skip ?? 0, take ?? 50), ct)).ToOkResult();

    private static async Task<Results<Ok<ClaimDto>, ProblemHttpResult>> GetAsync(string company, int id, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetClaimQuery(company, id), ct)).ToOkResult();

    private static async Task<Results<Created<ClaimDto>, ProblemHttpResult>> CreateAsync(string company, NewClaim b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateClaimCommand(company, b.EmployeeNumber, b.Input), ct)).ToCreatedResult(c => $"claims/{c.CompanyCode}/{c.Id}");

    private static async Task<Results<Ok<ClaimDto>, ProblemHttpResult>> UpdateAsync(string company, int id, ClaimEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateClaimCommand(company, id, b.Version, b.Input), ct)).ToOkResult();

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(string company, int id, ISender sender, CancellationToken ct) =>
        (await sender.Send(new DeleteClaimCommand(company, id), ct)).ToNoContentResult();

    private static async Task<Results<Ok<ClaimDto>, ProblemHttpResult>> SubmitAsync(string company, int id, VersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveClaimCommand(company, id, b.Version, ClaimStep.Submit), ct)).ToOkResult();

    private static async Task<Results<Ok<ClaimDto>, ProblemHttpResult>> ReopenAsync(string company, int id, VersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveClaimCommand(company, id, b.Version, ClaimStep.Reopen), ct)).ToOkResult();

    private static async Task<Results<Ok<ClaimDto>, ProblemHttpResult>> ApproveAsync(string company, int id, VersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveClaimCommand(company, id, b.Version, ClaimStep.Approve), ct)).ToOkResult();

    private static async Task<Results<Ok<ClaimDto>, ProblemHttpResult>> RejectAsync(string company, int id, RejectBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveClaimCommand(company, id, b.Version, ClaimStep.Reject, b.Reason), ct)).ToOkResult();

    private static async Task<Results<Ok<ClaimDto>, ProblemHttpResult>> PostAsync(string company, int id, VersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new PostClaimCommand(company, id, b.Version), ct)).ToOkResult();

    private static async Task<Results<Ok<ClaimDto>, ProblemHttpResult>> PayAsync(string company, int id, PayBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new PayClaimCommand(company, id, b.Version, b.PaidOn, b.PaidFrom, b.Reference), ct)).ToOkResult();
}
