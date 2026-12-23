using Carter;
using ModularBlazor.Module.ERP.Expenses.Web.Endpoints;

namespace ModularBlazor.Module.ERP.Expenses.Web;

public sealed class ExpensesRoutes : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // Problem details on the module's own groups (module code, unloads with it). One tag keeps one typed client (ExpensesClient).
        DashboardEndpoints.Map(app.MapGroup("/dashboard").WithTags("Expenses").AddEndpointFilter<ExpensesProblemsFilter>());
        CategoryEndpoints.Map(app.MapGroup("/categories").WithTags("Expenses").AddEndpointFilter<ExpensesProblemsFilter>());
        ClaimEndpoints.Map(app.MapGroup("/claims").WithTags("Expenses").AddEndpointFilter<ExpensesProblemsFilter>());
        PettyCashEndpoints.Map(app.MapGroup("/petty").WithTags("Expenses").AddEndpointFilter<ExpensesProblemsFilter>());
        ReportEndpoints.Map(app.MapGroup("/reports").WithTags("Expenses").AddEndpointFilter<ExpensesProblemsFilter>());
        EmployeeEndpoints.Map(app.MapGroup("/employees").WithTags("Expenses").AddEndpointFilter<ExpensesProblemsFilter>());
    }
}
