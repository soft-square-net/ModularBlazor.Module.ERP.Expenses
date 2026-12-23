# ModularBlazor.Module.ERP.Expenses

Expenses for the ModularBlazor ERP: expense claims and petty cash, booked through Finance. See `erp-architecture-plan.md`, phase 12 (slices X0 to X5).

**Status: X1 (module version 0.2.0).** Expense categories and claims. X0 gave the module, the company copy from MasterData and the employee copy from HR (`erp-hr.employee-changed.v1`).

### X1: categories and claims

- **Categories** per company (code, names in Arabic and English, *receipt required*, *VAT reclaimed*, active or not). A category holds no account: its code is what Finance's posting rule will use from X2. Never deleted, only switched off.
- **Claims**: an employee (from HR's copy; one who has left gets none), a purpose, up to 50 lines (date not in the future, category, description, receipt reference, amount with VAT included, the VAT part). Currency is the company's. Numbers read `EX-000042`.
- **Status:** draft (written and changed by whoever has `claims.write`), submitted, approved or rejected. The person who submitted a claim cannot approve or reject it (the claimant is an employee record, not a user, so the person who submits stands in for the claimant). A rejection needs a reason and the claim may be reopened as a draft, corrected and submitted again. Approved claims are locked; only a draft is deleted.
- **API** (`/api/erp-expenses`): `categories/{company}`, `claims/{company}` (filter by status, employee, `mine`; paged), `claims/{company}/{id}` and its moves `submit`, `approve`, `reject`, `reopen`, `employees/{company}`.
- **Permissions:** `erp-expenses.read`, `categories.write`, `claims.read`, `claims.write`, `claims.approve`, `export` (X4).
- **Screens** (menu *Expenses*): *Expense claims* and *Expense categories*, each a MudTail data table; the forms use plain inputs because MudTail has no form components yet.
- **Not yet:** payment and the entry in Finance (X2), petty cash (X3), reports (X4), approval limits by amount (an owner step).

## Plan

| Slice | Delivers |
| --- | --- |
| X0 **Done (pushed `ec7ab1f`)** | This repo: the module, company and employee copies, permissions, an empty page; added to the Suite as the twelfth module |
| X1 **Built (local)** | Expense categories and claims: draft, lines, submit, approve or reject by a second person |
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
