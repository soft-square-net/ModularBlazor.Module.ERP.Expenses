using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Expenses.Core.CategoryAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.ClaimAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Expenses.UseCases.Companies;
using ModularBlazor.Module.ERP.Expenses.UseCases.Ledger;

namespace ModularBlazor.Module.ERP.Expenses.UseCases.Reports;

public sealed record ReplayCount(string Event, int Count);

public sealed record ReplayDto(string Company, IReadOnlyList<ReplayCount> Sent);

/// <summary>
/// Sends <c>erp-expenses.claim-posted.v1</c> again for every claim Finance booked, as the claim is now, for a module that joined after the claim was booked (Reporting). The platform keeps
/// sent events for seven days only, so the event is built from the stored claim by the same code the booking uses, with the claim's send number as its version; a module that already holds
/// that version ignores it. <c>erp-expenses.posting-requested.v1</c> is not replayed: Finance would answer a repeat with a refusal this module would read as an answer about the claim.
/// </summary>
public sealed record ReplayCommand(string Company) : ICommand<Result<ReplayDto>>;

public sealed class ReplayHandler(IRepository<ExpenseClaim> claims, IReadRepository<ExpenseCategory> categories, CompanyDirectory companies, IIntegrationEvents events) : ICommandHandler<ReplayCommand, Result<ReplayDto>>
{
    internal const int PageSize = 100;

    public async ValueTask<Result<ReplayDto>> Handle(ReplayCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, ReplayDto>();
        var sent = 0;
        var kinds = (await categories.ListAsync(new CategoriesOfCompanySpec(company.Value.Code), ct)).ToList();
        for (var skip = 0; ; skip += PageSize)
        {
            var batch = await claims.ListAsync(new BookedClaimsOfCompanySpec(company.Value.Code, skip, PageSize), ct);
            foreach (var claim in batch)
            {
                LedgerRequests.PublishPosted(events, claim, kinds);
                sent++;
            }
            await claims.SaveChangesAsync(ct); // publishing writes outbox rows into the context; no claim changed
            if (batch.Count < PageSize) break;
        }
        return new ReplayDto(company.Value.Code, [new ReplayCount(ExpensesEvents.ClaimPosted, sent)]);
    }
}
