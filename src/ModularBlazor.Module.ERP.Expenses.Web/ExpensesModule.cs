using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Contracts;
using ModularBlazor.Module.ERP.Expenses.Web.Configurations;

namespace ModularBlazor.Module.ERP.Expenses.Web;

public sealed class ExpensesModule : IRuntimeModule
{
    public ModuleManifest Manifest { get; } = new("erp-expenses", "Expenses", "0.1.0", "erp-expenses")
    {
        Description = "ERP expenses: expense claims and petty cash, booked through Finance. This slice (X0) has the module, its company and employee copies and an empty page.",
        DefaultSettings = new Dictionary<string, string?> { ["Expenses:ApiBaseUrl"] = "" },
        Permissions = ExpensesPermissions.All,
        Subscriptions = ExpensesEvents.Subscriptions
    };

    public void ConfigureServices(IServiceCollection services, IConfiguration settings) => services.AddServiceConfigs(settings);
}
