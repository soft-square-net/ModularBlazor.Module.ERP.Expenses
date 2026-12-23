using soft.square.net.ModularBlazor.Abstractions;
using soft.square.net.ModularBlazor.Abstractions.Shell;

// Default settings of this client module: read by the WebApi's client-modules core module when the file is uploaded.
// Open to every signed-in user: what each one may do is decided by the API (erp-expenses.* permissions in the user's
// tenant), and the page shows its answer.
[assembly: ClientModule(Name = "Expenses", Layout = "default", RoutePrefixes = new[] { "erp-expenses" },
    Dependencies = new[] { "ModularBlazor.Module.ERP.Expenses.Client" }, Styles = new[] { "erp-expenses.css" })]

// Its group in the main menu. The title is English; i18n/ar.json translates it.
[assembly: MenuGroup("expenses", "Expenses", Icon = "chart-bar", Order = 60)]
[assembly: MenuLink("erp-expenses-dashboard", "Dashboard", "erp-expenses/dashboard", Parent = "expenses", Order = 0)]
[assembly: MenuLink("erp-expenses-claims", "Expense claims", "erp-expenses/claims", Parent = "expenses", Order = 10)]
[assembly: MenuLink("erp-expenses-categories", "Expense categories", "erp-expenses/categories", Parent = "expenses", Order = 20)]
[assembly: MenuLink("erp-expenses-petty-cash", "Petty cash", "erp-expenses/petty-cash", Parent = "expenses", Order = 30)]
[assembly: MenuLink("erp-expenses-reports", "Expense reports", "erp-expenses/reports", Parent = "expenses", Order = 40)]
