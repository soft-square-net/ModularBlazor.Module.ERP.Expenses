using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Expenses.Infrastructure;
using ModularBlazor.Module.ERP.Expenses.UseCases;
using ModularBlazor.Module.ERP.Expenses.UseCases.Companies;
using ModularBlazor.Module.ERP.Expenses.UseCases.Employees;
using ModularBlazor.Module.ERP.Expenses.UseCases.Ledger;

namespace ModularBlazor.Module.ERP.Expenses.Web.Configurations;

public static class ServiceConfigs
{
    public static IServiceCollection AddServiceConfigs(this IServiceCollection services, IConfiguration settings)
    {
        services.Configure<ExpensesOptions>(settings.GetSection("Expenses"));
        services.AddInfrastructureServices();
        services.AddScoped<CompanyDirectory>();
        services.TryAddSingleton(TimeProvider.System);

        // Integration event handlers, by pattern; the same patterns are the manifest's Subscriptions.
        services.AddIntegrationHandler<CompanyChangedHandler>(ExpensesEvents.CompanyChanged);
        services.AddIntegrationHandler<EmployeeChangedHandler>(ExpensesEvents.EmployeeChanged);
        services.AddIntegrationHandler<EntryPostedHandler>(ExpensesEvents.EntryPosted);
        services.AddIntegrationHandler<PostingRejectedHandler>(ExpensesEvents.PostingRejected);

        services.AddMediatorSourceGen();
        return services;
    }
}
