namespace ModularBlazor.Module.ERP.Expenses.Core.CategoryAggregate;

/// <summary>What is typed on the category form.</summary>
public sealed record CategoryDetails(string? NameEn, string? NameAr, bool ReceiptRequired, bool VatReclaimable);

/// <summary>
/// A kind of expense of a company (travel, meals, office supplies). The accountant later sets, in Finance, which account each category's code goes to
/// (the code is the posting role); the category itself holds no account. A category is deactivated, never deleted: claims keep its code.
/// </summary>
public sealed class ExpenseCategory : AggregateRoot<int>, ITenantOwned
{
    private ExpenseCategory() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Code { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";

    /// <summary>A line of this category needs a receipt reference.</summary>
    public bool ReceiptRequired { get; private set; }

    /// <summary>The VAT on a receipt of this category is reclaimed (booked apart from the expense when the claim is posted).</summary>
    public bool VatReclaimable { get; private set; }

    public bool IsActive { get; private set; }
    public int Version { get; private set; }

    public static ExpenseCategory Create(string companyCode, string code, CategoryDetails details)
    {
        var item = new ExpenseCategory { CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength), Code = Rules.Code(code), IsActive = true };
        item.Set(details);
        return item;
    }

    public void Update(CategoryDetails details, bool isActive)
    {
        Set(details);
        IsActive = isActive;
        Version++;
    }

    private void Set(CategoryDetails d)
    {
        var (en, ar) = Rules.Names(d.NameEn, d.NameAr);
        (NameEn, NameAr, ReceiptRequired, VatReclaimable) = (en, ar, d.ReceiptRequired, d.VatReclaimable);
    }
}

public sealed class CategoriesOfCompanySpec : Specification<ExpenseCategory>
{
    public CategoriesOfCompanySpec(string company) => Query.Where(c => c.CompanyCode == company).OrderBy(c => c.Code);
}

public sealed class CategoryByCodeSpec : SingleResultSpecification<ExpenseCategory>
{
    public CategoryByCodeSpec(string company, string code) => Query.Where(c => c.CompanyCode == company && c.Code == code);
}
