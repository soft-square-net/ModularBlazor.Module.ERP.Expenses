using System.Reflection;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Tenancy;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Expenses.Core.CategoryAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.ClaimAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.PettyCashAggregate;

namespace ModularBlazor.Module.ERP.Expenses.Infrastructure.Data;

/// <summary>
/// The module's tenant data: schema "erp_expenses" in each tenant's database (table prefix on engines without schemas). The platform's
/// <see cref="TenantDbContext"/> adds the tenant filter on every <c>ITenantOwned</c> entity, stamps the tenant on save and dispatches domain events.
/// The mappings are the <c>IEntityTypeConfiguration</c> classes in <c>Data/Config</c>; the migrations, one set per engine, are in <c>Data/Migrations/&lt;Provider&gt;</c>.
/// The module publishes no events; the integration tables are here for the inbox the host delivers subscribed events to.
/// </summary>
public sealed class ExpensesDbContext(DbContextOptions<ExpensesDbContext> options, ITenantContext tenant) : TenantDbContext(options, tenant)
{
    protected override string Schema => "erp_expenses";

    protected override bool UsesIntegrationEvents => true;

    public DbSet<CompanyCopy> Companies => Set<CompanyCopy>();
    public DbSet<EmployeeCopy> Employees => Set<EmployeeCopy>();
    public DbSet<ExpenseCategory> Categories => Set<ExpenseCategory>();
    public DbSet<ExpenseClaim> Claims => Set<ExpenseClaim>();
    public DbSet<PettyCashFloat> Floats => Set<PettyCashFloat>();

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
}
