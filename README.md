# ModularBlazor.Module.ERP.Expenses

Expenses for the ModularBlazor ERP: expense claims and petty cash, booked through Finance. See `erp-architecture-plan.md`, phase 12 (slices X0 to X5).

**Status: P3 addition (module version 0.6.0).** Expense categories and claims, booked and paid through Finance, petty cash floats, and reports. X0 gave the module, the company copy from MasterData and the employee copy from HR (`erp-hr.employee-changed.v1`).

### X1: categories and claims

- **Categories** per company (code, names in Arabic and English, *receipt required*, *VAT reclaimed*, active or not). A category holds no account: its code is what Finance's posting rule will use from X2. Never deleted, only switched off.
- **Claims**: an employee (from HR's copy; one who has left gets none), a purpose, up to 50 lines (date not in the future, category, description, receipt reference, amount with VAT included, the VAT part). Currency is the company's. Numbers read `EX-000042`.
- **Status:** draft (written and changed by whoever has `claims.write`), submitted, approved or rejected. The person who submitted a claim cannot approve or reject it (the claimant is an employee record, not a user, so the person who submits stands in for the claimant). A rejection needs a reason and the claim may be reopened as a draft, corrected and submitted again. Approved claims are locked; only a draft is deleted.
- **API** (`/api/erp-expenses`): `categories/{company}`, `claims/{company}` (filter by status, employee, `mine`; paged), `claims/{company}/{id}` and its moves `submit`, `approve`, `reject`, `reopen`, `employees/{company}`.
- **Permissions:** `erp-expenses.read`, `categories.write`, `claims.read`, `claims.write`, `claims.approve`, `export` (X4).
- **Screens** (menu *Expenses*): *Expense claims* and *Expense categories*, each a MudTail data table; the forms use plain inputs because MudTail has no form components yet.
- **Not yet:** approval limits by amount (an owner step).

### X2: booking and payment through Finance

- **Send to Finance** (permission `claims.post`) on an approved claim publishes `erp-expenses.posting-requested.v1`, document type `expense-claim`, document id `HQ:42`, dated the day of approval. The module sends amounts by role, never accounts. Finance answers `entry-posted` or `posting-rejected`; the claim shows the entry number or the reason, and a refused claim is sent again (the send number goes up, an answer to an older send is ignored).
- **Pay** (permission `claims.pay`) on a claim Finance has booked: the day (not before approval, not in the future), where from (`cash` or `bank`) and a reference. It publishes document type `expense-payment` the same way; a refused payment is sent again. A claim is *paid* when Finance books the payment.
- **Status words** in lists: draft, submitted, rejected, approved (not yet booked), posted (booked in Finance), paid.
- **Roles the accountant must set in Finance** (a posting rule per document type and role gives the account and the side):

| Document type | Role | Amount | Normal side |
| --- | --- | --- | --- |
| `expense-claim` | `expense-{category code, lower case}` (one per category used) | the category's lines, less the VAT when the category's VAT is reclaimed | debit |
| `expense-claim` | `input-vat` | the VAT of categories whose VAT is reclaimed | debit |
| `expense-claim` | `employee-payable` | the whole claim | credit |
| `expense-payment` | `employee-payable` | the whole claim | debit |
| `expense-payment` | `payment-cash` or `payment-bank` | the whole claim | credit |

  Without a rule Finance refuses the request with the reason, and the claim can be sent again after the rule is added.

## Plan

| Slice | Delivers |
| --- | --- |
| X0 **Done (pushed `ec7ab1f`)** | This repo: the module, company and employee copies, permissions, an empty page; added to the Suite as the twelfth module |
| X1 **Done (pushed `0af76ae`)** | Expense categories and claims: draft, lines, submit, approve or reject by a second person |
| X2 **Built (local)** | Payment and posting through Finance (document types `expense-claim`, `expense-payment`; roles, never accounts) |
| X3 **Built (local)** | Petty cash floats: custodian, limit, vouchers, replenish, count (`petty-cash-expense`, `petty-cash-replenish`) |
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

### X3: petty cash floats

- A **float** is cash kept by one custodian (an employee of the company, not one who has left) up to a **limit**. Its balance moves only by numbered **vouchers** (`CASH-1-0007`) that are never changed or deleted; a mistake is put right by the next voucher. A float is switched off only when empty.
- **Spend** (`petty.spend`): date, active category, amount, VAT in the amount, receipt reference (required if the category says so). Never more than the balance, never in the future.
- **Put money in** (`petty.replenish`): from `cash` or `bank`; an empty amount means up to the limit; never above the limit.
- **Count** (`petty.spend`): the custodian enters the cash counted; the balance becomes that and the difference (over or short) is booked.
- **Send again** (`petty.replenish`): a voucher Finance refused is sent again with the next send number; an older answer is ignored.
- Permissions: `petty.read`, `petty.write` (floats and custodian), `petty.spend`, `petty.replenish`.
- **Roles the accountant must set in Finance** (document id `HQ:CASH-1:7`, dated the voucher's day):

| Document type | Role | Amount | Normal side |
| --- | --- | --- | --- |
| `petty-cash-expense` | `expense-{category code}` | the spend, less the VAT when the category's VAT is reclaimed | debit |
| `petty-cash-expense` | `input-vat` | the reclaimed VAT | debit |
| `petty-cash-expense` | `petty-cash-float` | the spend | credit |
| `petty-cash-replenish` | `petty-cash-float` | the money put in | debit |
| `petty-cash-replenish` | `payment-cash` or `payment-bank` | the money put in | credit |
| `petty-cash-count` | `petty-cash-float` | the difference, negative when short | debit |
| `petty-cash-count` | `petty-cash-difference` | the same difference | credit |

  A short count is negative, so each rule takes the other side: the float is credited and the difference account debited. A count that finds no difference books nothing.

### X4: reports, Excel and Reporting's tile

- **Spending by category and month** (`claims.read`; page *Expense reports*): approved claims of a year by the month they were approved, per category (line amounts, VAT included), plus a table per employee. A claim counts from its approval, whether or not Finance has booked it.
- **Petty cash balances** (`petty.read`): every float with custodian, limit, balance, date of the last count and how many vouchers Finance has not booked (waiting or refused).
- **Excel** (`erp-expenses.export`): each report downloads as a workbook (spending has two sheets: by category and month, by employee), in English or Arabic by the user's language. `GET /api/erp-expenses/reports/{company}/spending[/export]?year=` and `/floats[/export]`.
- **`erp-expenses.claim-posted.v1`**: published when Finance books a claim (company, claim id and number, the claim's day, currency, entry number, send number as `Version`, total, and per category its total; never a line, a description or an employee). Reporting keeps it for its *Expenses* dashboard tile (needs `erp-expenses.claims.read` too). A repeated answer from Finance publishes nothing twice.
- **Replay** (`erp-expenses.replay`): `POST /api/erp-expenses/reports/{company}/replay` sends the event again for every booked claim, for a Reporting that joined later; a copy that holds the version ignores it. Petty cash vouchers send no event for Reporting.

### A project on a claim line (Projects P3, 0.6.0)

A claim line has an optional **project code** (a Projects module project, up to 20 letters, digits or hyphens, in capitals; this module does not check it). The claim's posting request then has one `expense-{category}` line **per category and project**, the project as the line's **cost centre**, so Finance's ledger can be read by project. `erp-expenses.claim-posted.v1` gains an optional `Projects` list (project code and amount without the reclaimed VAT); Projects keeps it for its costs screen. The claim form and card have a *Project* column. Existing claims have no project and are unchanged (a new nullable column, one migration per database).

### X5: what the Suite walk showed

The module was run in the Suite playground (claim, second-person approval, send to Finance, payment, a float topped up, spent and counted, reports, replay, Reporting's tile). Entries were as expected: claim 100 + VAT 14 against employee payables 114; payment 114 against the bank; a spend 50 + 7 against the float; a short count of 3 against *cash over and short*. Three fixes came out of it:

- **Dates: the latest allowed day is tomorrow by the UTC clock.** The date fields default to the browser's today; for people east of UTC (Egypt) that is already tomorrow on the server, and the claim was refused as "in the future". The same rule now applies to claim lines, payments and float vouchers.
- **Finance's answer no longer changes a float's version.** A person spending or counting right after Finance answered got "changed by someone else". Only a person's changes bump the version now.
- **"Approved by / Rejected by"** showed the wrong label on booked and paid claims.

Owner notes:

- **The employee copy fills from HR's `employee-changed` event.** In a company whose employees existed before Expenses was added, the list stays empty until HR sends them again: run HR's replay (`POST /api/erp-hr/employees/{company}/replay`, permission `erp-hr.replay`).
- The claim card shows who wrote, submitted and decided as a user id, not a name (names live in Identity; no module here reads them). Left as is.
- The posting rules (Finance, per document type and role) must exist before the first claim is sent: see the table above.
