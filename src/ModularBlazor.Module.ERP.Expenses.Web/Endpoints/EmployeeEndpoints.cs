using ModularBlazor.Module.ERP.Expenses.UseCases.Claims;

namespace ModularBlazor.Module.ERP.Expenses.Web.Endpoints;

/// <summary>The employees a claim can be written for, from HR's copy (number, name, status; nothing else).</summary>
public static class EmployeeEndpoints
{
    public static void Map(IEndpointRouteBuilder group) =>
        group.MapGet("/{company}", ListAsync).RequirePermission(ExpensesPermissions.ClaimsRead).WithName("Expenses_ListEmployees");

    private static async Task<Ok<IReadOnlyList<ClaimEmployeeDto>>> ListAsync(string company, string? search, ISender sender, CancellationToken ct) =>
        TypedResults.Ok(await sender.Send(new ListClaimEmployeesQuery(company, search), ct));
}
