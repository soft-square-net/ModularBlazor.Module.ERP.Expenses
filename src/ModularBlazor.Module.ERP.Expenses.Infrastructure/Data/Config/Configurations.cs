using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularBlazor.Module.ERP.Expenses.Core;
using ModularBlazor.Module.ERP.Expenses.Core.CategoryAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.ClaimAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.PettyCashAggregate;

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
            line.Property(l => l.ProjectCode).HasMaxLength(Rules.ProjectCodeMaxLength);
            line.Property(l => l.Amount).HasPrecision(18, 2);
            line.Property(l => l.VatAmount).HasPrecision(18, 2);
            line.HasIndex("ClaimId", nameof(ClaimLine.Number)).IsUnique();
        });
        claim.Navigation(c => c.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class PettyCashFloatConfiguration : IEntityTypeConfiguration<PettyCashFloat>
{
    public void Configure(EntityTypeBuilder<PettyCashFloat> petty)
    {
        petty.ToTable("petty_cash_floats");
        petty.Property(f => f.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        petty.Property(f => f.Code).HasMaxLength(Rules.CodeMaxLength);
        petty.Property(f => f.NameEn).HasMaxLength(Rules.NameMaxLength);
        petty.Property(f => f.NameAr).HasMaxLength(Rules.NameMaxLength);
        petty.Property(f => f.CustodianNumber).HasMaxLength(20);
        petty.Property(f => f.Currency).HasMaxLength(3);
        petty.Property(f => f.Limit).HasPrecision(18, 2);
        petty.Property(f => f.Balance).HasPrecision(18, 2);
        petty.Property(f => f.Version).IsConcurrencyToken();
        petty.HasIndex(f => new { f.TenantId, f.CompanyCode, f.Code }).IsUnique();
        petty.OwnsMany(f => f.Vouchers, v =>
        {
            v.ToTable("petty_cash_vouchers");
            v.WithOwner().HasForeignKey("FloatId");
            v.HasKey(x => x.Id);
            v.Property(x => x.Kind).HasConversion<string>().HasMaxLength(20);
            v.Property(x => x.Amount).HasPrecision(18, 2);
            v.Property(x => x.Effect).HasPrecision(18, 2);
            v.Property(x => x.BalanceAfter).HasPrecision(18, 2);
            v.Property(x => x.VatAmount).HasPrecision(18, 2);
            v.Property(x => x.Counted).HasPrecision(18, 2);
            v.Property(x => x.CategoryCode).HasMaxLength(Rules.CodeMaxLength);
            v.Property(x => x.Description).HasMaxLength(Rules.DescriptionMaxLength);
            v.Property(x => x.ReceiptRef).HasMaxLength(Rules.ReceiptMaxLength);
            v.Property(x => x.PaidFrom).HasMaxLength(10);
            v.Property(x => x.Reference).HasMaxLength(Rules.ReceiptMaxLength);
            v.Property(x => x.LedgerStatus).HasConversion<string>().HasMaxLength(20);
            v.Property(x => x.LedgerEntry).HasMaxLength(50);
            v.Property(x => x.LedgerCode).HasMaxLength(50);
            v.Property(x => x.LedgerReason).HasMaxLength(Rules.ReasonMaxLength);
            v.Property(x => x.CreatedBy).HasMaxLength(100);
            v.HasIndex("FloatId", nameof(PettyCashVoucher.Number)).IsUnique();
        });
        petty.Navigation(f => f.Vouchers).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
