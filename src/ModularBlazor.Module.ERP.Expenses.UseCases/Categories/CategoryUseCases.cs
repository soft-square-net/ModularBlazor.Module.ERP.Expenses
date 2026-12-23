using ModularBlazor.Module.ERP.Expenses.Core.CategoryAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Expenses.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Expenses.UseCases.Categories;

public sealed record CategoryDto(string CompanyCode, string Code, string NameEn, string NameAr, bool ReceiptRequired, bool VatReclaimable, bool IsActive, int Version)
{
    public static CategoryDto Of(ExpenseCategory c) => new(c.CompanyCode, c.Code, c.NameEn, c.NameAr, c.ReceiptRequired, c.VatReclaimable, c.IsActive, c.Version);
}

public sealed record CategoryInput(string? NameEn, string? NameAr, bool ReceiptRequired, bool VatReclaimable)
{
    internal CategoryDetails ToDetails() => new(NameEn, NameAr, ReceiptRequired, VatReclaimable);
}

public sealed record ListCategoriesQuery(string Company) : IQuery<Result<IReadOnlyList<CategoryDto>>>;

public sealed class ListCategoriesHandler(IReadRepository<ExpenseCategory> categories, CompanyDirectory companies) : IQueryHandler<ListCategoriesQuery, Result<IReadOnlyList<CategoryDto>>>
{
    public async ValueTask<Result<IReadOnlyList<CategoryDto>>> Handle(ListCategoriesQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<CategoryDto>>();
        return Result<IReadOnlyList<CategoryDto>>.Success([.. (await categories.ListAsync(new CategoriesOfCompanySpec(company.Value.Code), ct)).Select(CategoryDto.Of)]);
    }
}

public sealed record CreateCategoryCommand(string Company, string Code, CategoryInput Input) : ICommand<Result<CategoryDto>>;

public sealed class CreateCategoryHandler(IRepository<ExpenseCategory> categories, CompanyDirectory companies) : ICommandHandler<CreateCategoryCommand, Result<CategoryDto>>
{
    public async ValueTask<Result<CategoryDto>> Handle(CreateCategoryCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, CategoryDto>();
        var item = ExpenseCategory.Create(company.Value.Code, command.Code, command.Input.ToDetails());
        if (await categories.FirstOrDefaultAsync(new CategoryByCodeSpec(item.CompanyCode, item.Code), ct) is not null)
            return Result<CategoryDto>.Conflict($"The category {item.Code} already exists in {item.CompanyCode}.");
        await categories.AddAsync(item, ct);
        return CategoryDto.Of(item);
    }
}

public sealed record UpdateCategoryCommand(string Company, string Code, int Version, CategoryInput Input, bool IsActive) : ICommand<Result<CategoryDto>>;

/// <summary>Changes a category. Claims already written keep their lines; a deactivated category is refused on new lines.</summary>
public sealed class UpdateCategoryHandler(IRepository<ExpenseCategory> categories) : ICommandHandler<UpdateCategoryCommand, Result<CategoryDto>>
{
    public async ValueTask<Result<CategoryDto>> Handle(UpdateCategoryCommand command, CancellationToken ct)
    {
        var company = command.Company.Trim().ToUpperInvariant();
        var code = command.Code.Trim().ToUpperInvariant();
        var item = await categories.FirstOrDefaultAsync(new CategoryByCodeSpec(company, code), ct);
        if (item is null) return Result<CategoryDto>.NotFound($"There is no category {command.Code} in {command.Company}.");
        if (item.Version != command.Version) return Result<CategoryDto>.Conflict(Stale.Message($"The category {code}"));
        item.Update(command.Input.ToDetails(), command.IsActive);
        await categories.UpdateAsync(item, ct);
        return CategoryDto.Of(item);
    }
}
