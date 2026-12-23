using soft.square.net.ModularBlazor.Abstractions;

// The Expenses API client as a hidden client module (catalog id "ModularBlazor.Module.ERP.Expenses.Client"): no pages, no menu
// entry; it is loaded when a module that lists it in Dependencies is, and those modules resolve its types from it.
[assembly: ClientModule(Name = "Expenses API client", Hidden = true)]
