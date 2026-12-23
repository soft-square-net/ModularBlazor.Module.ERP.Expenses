using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularBlazor.Module.ERP.Expenses.Core;
using ModularBlazor.Module.ERP.Expenses.Core.CategoryAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.ClaimAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.EmployeeAggregate;

namespace ModularBlazor.Module.ERP.Expenses.Infrastructure.Data.Config;

public sealed class CompanyCopyConfiguration : IEntityTypeConfiguration<CompanyCopy>
{
    public void Configure(EntityTypeBuilder<CompanyCopy> company)
    {
        company.ToTable("companies");
        company.Property(c => c.Code).HasMaxLength(Rules.CompanyCodeMaxLength);
        company.Property(c => c.NameEn).HasMaxLength(Rules.NameMaxLength);
        company.Property(c => c.NameAr).HasMaxLength(Rules.NameMaxLength);
        company.Property(c => c.BaseCurrency).HasMaxLength(3);
        company.HasIndex(c => new { c.TenantId, c.Code }).IsUnique();
    }
}

public sealed class EmployeeCopyConfiguration : IEntityTypeConfiguration<EmployeeCopy>
{
    public void Configure(EntityTypeBuilder<EmployeeCopy> employee)
    {
        employee.ToTable("employees");
        employee.Property(e => e.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        employee.Property(e => e.Number).HasMaxLength(20);
        employee.Property(e => e.NameEn).HasMaxLength(Rules.NameMaxLength);
        employee.Property(e => e.NameAr).HasMaxLength(Rules.NameMaxLength);
        employee.Property(e => e.Status).HasMaxLength(20);
        employee.Property(e => e.DepartmentPath).HasMaxLength(500);
        employee.HasIndex(e => new { e.TenantId, e.CompanyCode, e.Number }).IsUnique();
    }
}

public sealed class ExpenseCategoryConfiguration : IEntityTypeConfiguration<ExpenseCategory>
{
    public void Configure(EntityTypeBuilder<ExpenseCategory> category)
    {
        category.ToTable("expense_categories");
        category.Property(c => c.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        category.Property(c => c.Code).HasMaxLength(Rules.CodeMaxLength);
        category.Property(c => c.NameEn).HasMaxLength(Rules.NameMaxLength);
        category.Property(c => c.NameAr).HasMaxLength(Rules.NameMaxLength);
        category.Property(c => c.Version).IsConcurrencyToken();
        category.HasIndex(c => new { c.TenantId, c.CompanyCode, c.Code }).IsUnique();
    }
}

public sealed class ExpenseClaimConfiguration : IEntityTypeConfiguration<ExpenseClaim>
{
    public void Configure(EntityTypeBuilder<ExpenseClaim> claim)
    {
        claim.ToTable("expense_claims");
        claim.Property(c => c.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        claim.Property(c => c.EmployeeNumber).HasMaxLength(20);
        claim.Property(c => c.Currency).HasMaxLength(3);
        claim.Property(c => c.Purpose).HasMaxLength(Rules.PurposeMaxLength);
        claim.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);
        claim.Property(c => c.CreatedBy).HasMaxLength(100);
        claim.Property(c => c.SubmittedBy).HasMaxLength(100);
        claim.Property(c => c.DecidedBy).HasMaxLength(100);
        claim.Property(c => c.RejectedReason).HasMaxLength(Rules.ReasonMaxLength);
        claim.Property(c => c.Version).IsConcurrencyToken();
        claim.Property(c => c.LedgerStatus).HasConversion<string>().HasMaxLength(20);
        claim.Property(c => c.LedgerEntry).HasMaxLength(50);
        claim.Property(c => c.LedgerCode).HasMaxLength(50);
        claim.Property(c => c.LedgerReason).HasMaxLength(Rules.ReasonMaxLength);
        claim.Property(c => c.PaymentStatus).HasConversion<string>().HasMaxLength(20);
        claim.Property(c => c.PaymentEntry).HasMaxLength(50);
        claim.Property(c => c.PaymentCode).HasMaxLength(50);
        claim.Property(c => c.PaymentReason).HasMaxLength(Rules.ReasonMaxLength);
        claim.Property(c => c.PaidFrom).HasMaxLength(10);
        claim.Property(c => c.PaymentReference).HasMaxLength(Rules.ReceiptMaxLength);
        claim.Property(c => c.PaidBy).HasMaxLength(100);
        claim.Ignore(c => c.Total).Ignore(c => c.IsPaid).Ignore(c => c.LedgerDate);
        claim.HasIndex(c => new { c.TenantId, c.CompanyCode, c.Status });
        claim.HasIndex(c => new { c.TenantId, c.CompanyCode, c.EmployeeNumber });
        claim.OwnsMany(c => c.Lines, line =>
        {
            line.ToTable("expense_claim_lines");
            line.WithOwner().HasForeignKey("ClaimId");
            line.HasKey(l => l.Id);
            line.Property(l => l.CategoryCode).HasMaxLength(Rules.CodeMaxLength);
            line.Property(l => l.Description).HasMaxLength(Rules.DescriptionMaxLength);
            line.Property(l => l.ReceiptRef).HasMaxLength(Rules.ReceiptMaxLength);
            line.Property(l => l.Amount).HasPrecision(18, 2);
            line.Property(l => l.VatAmount).HasPrecision(18, 2);
            line.HasIndex("ClaimId", nameof(ClaimLine.Number)).IsUnique();
        });
        claim.Navigation(c => c.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
