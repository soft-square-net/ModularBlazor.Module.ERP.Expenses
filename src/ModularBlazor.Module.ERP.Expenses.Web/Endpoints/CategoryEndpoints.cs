using ModularBlazor.Module.ERP.Expenses.UseCases.Categories;

namespace ModularBlazor.Module.ERP.Expenses.Web.Endpoints;

/// <summary>A company's expense categories.</summary>
public static class CategoryEndpoints
{
    public sealed record NewCategory(string Code, CategoryInput Input);
    public sealed record CategoryEdit(int Version, CategoryInput Input, bool IsActive);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", ListAsync).RequirePermission(ExpensesPermissions.ClaimsRead).WithName("Expenses_ListCategories");
        group.MapPost("/{company}", CreateAsync).RequirePermission(ExpensesPermissions.CategoriesWrite).WithName("Expenses_CreateCategory");
        group.MapPut("/{company}/{code}", UpdateAsync).RequirePermission(ExpensesPermissions.CategoriesWrite).WithName("Expenses_UpdateCategory");
    }

    private static async Task<Results<Ok<IReadOnlyList<CategoryDto>>, ProblemHttpResult>> ListAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListCategoriesQuery(company), ct)).ToOkResult();

    private static async Task<Results<Created<CategoryDto>, ProblemHttpResult>> CreateAsync(string company, NewCategory b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateCategoryCommand(company, b.Code, b.Input), ct)).ToCreatedResult(c => $"categories/{c.CompanyCode}/{c.Code}");

    private static async Task<Results<Ok<CategoryDto>, ProblemHttpResult>> UpdateAsync(string company, string code, CategoryEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateCategoryCommand(company, code, b.Version, b.Input, b.IsActive), ct)).ToOkResult();
}
