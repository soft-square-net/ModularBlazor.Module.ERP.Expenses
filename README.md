# ModularBlazor.Module.ERP.Expenses

Expenses for the ModularBlazor ERP: expense claims and petty cash, booked through Finance. See `erp-architecture-plan.md`, phase 12 (slices X0 to X5).

**Status: X0 (module version 0.1.0).** The module from the template (copied from FixedAssets' first slice): the company copy from MasterData, the employee copy from HR (`erp-hr.employee-changed.v1`), the permissions `erp-expenses.read` and `.export`, an empty page. Nothing is recorded yet.

## Plan

| Slice | Delivers |
| --- | --- |
| X0 **Done (local)** | This repo: the module, company and employee copies, permissions, an empty page; to be added to the Suite as the twelfth module |
| X1 | Expense categories and claims: draft, lines, submit, approve or reject by a second person |
| X2 | Payment and posting through Finance (document types `expense-claim`, `expense-payment`; roles, never accounts) |
| X3 | Petty cash floats: custodian, limit, vouchers, replenish, count (`petty-cash-expense`, `petty-cash-replenish`) |
| X4 | Reports and Excel; an event for Reporting's dashboard |
| X5 | Run in the Suite against the ledger; replay for a module added later |

Assumed until answered: the module holds no accounts; the accountant sets the posting rules and the categories' accounts; approval is by a different person than the claimant. Owner steps: categories and accounts, approval limits, VAT reclaim on receipts, float limit per custodian.

## Layout

Same layers as the other ERP modules: `Core` (company copy), `UseCases`, `Infrastructure` (EF Core, migrations for PostgreSQL, SQL Server, MySQL and Oracle, tested on PostgreSQL only, HTTP to MasterData), `Web` (module entry, endpoint), `Client` (NSwag client from `src/openapi/erp-expenses.json`), `Admin` (Blazor screen, Arabic and English). Tests: unit, integration (PostgreSQL in a container), Admin (bUnit).
Module id and route `erp-expenses`; settings section `Expenses` (`ApiBaseUrl`); schema `erp_expenses`; API under `/api/erp-expenses`.

## Developing

```powershell
dotnet build ModularBlazor.Module.ERP.Expenses.slnx
dotnet run --project tests/ModularBlazor.Module.ERP.Expenses.UnitTests
dotnet run --project tests/ModularBlazor.Module.ERP.Expenses.IntegrationTests   # needs Docker
dotnet run --project tests/ModularBlazor.Module.ERP.Expenses.Admin.Tests
```
