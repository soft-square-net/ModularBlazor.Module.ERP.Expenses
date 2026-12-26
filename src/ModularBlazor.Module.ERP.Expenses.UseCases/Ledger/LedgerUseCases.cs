using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Expenses.Core.CategoryAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.ClaimAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.PettyCashAggregate;
using ModularBlazor.Module.ERP.Expenses.UseCases.Claims;

namespace ModularBlazor.Module.ERP.Expenses.UseCases.Ledger;

// The messages as Finance reads and writes them (its own copy of them). A shape never changes.

public sealed record DocumentRef(string SourceModule, string DocumentType, string DocumentId, int Version);

/// <param name="Amount">In the request's currency; positive is the side of the company's posting rule, negative takes back.</param>
public sealed record PostingLine(string Role, decimal Amount, string? CostCentre = null);

/// <summary><c>erp-expenses.posting-requested.v1</c>.</summary>
public sealed record PostingRequested(DocumentRef Document, string CompanyCode, DateOnly Date, string Currency, IReadOnlyList<PostingLine> Lines, string? Description = null);

/// <summary><c>erp-finance.entry-posted.v1</c>.</summary>
public sealed record EntryPosted(DocumentRef Document, string CompanyCode, string EntryNumber, DateOnly Date);

/// <summary><c>erp-finance.posting-rejected.v1</c>.</summary>
public sealed record PostingRejected(DocumentRef Document, string CompanyCode, string Code, string Reason);

/// <summary>
/// What a claim and its payment ask of Finance: amounts by role, never accounts. The company's posting rules for each document type say which account each role is and which
/// side it takes, so the accountant chooses them:
/// <list type="bullet">
/// <item><c>expense-claim</c>: one <c>expense-{category code}</c> line per category (the amount without the reclaimed VAT), <c>input-vat</c> for the VAT of categories whose VAT is reclaimed,
/// and <c>employee-payable</c> for the whole claim (what the company now owes the employee).</item>
/// <item><c>expense-payment</c>: <c>employee-payable</c> and <c>payment-cash</c> or <c>payment-bank</c>, each for the amount paid.</item>
/// </list>
/// </summary>
public static class LedgerRequests
{
    public const string SourceModule = "erp-expenses";
    public const string ClaimType = "expense-claim";
    public const string PaymentType = "expense-payment";
    public const string PayableRole = "employee-payable";
    public const string VatRole = "input-vat";

    public const string PettyExpenseType = "petty-cash-expense";
    public const string PettyReplenishType = "petty-cash-replenish";
    public const string PettyCountType = "petty-cash-count";
    public const string FloatRole = "petty-cash-float";
    public const string DifferenceRole = "petty-cash-difference";

    public static bool IsPettyCash(string? documentType) => documentType is PettyExpenseType or PettyReplenishType or PettyCountType;

    public static string IdOf(PettyCashFloat petty, PettyCashVoucher voucher) => $"{petty.CompanyCode}:{petty.Code}:{voucher.Number}";

    public static string TypeOf(PettyCashVoucher voucher) => voucher.Kind switch
    {
        VoucherKind.Spend => PettyExpenseType,
        VoucherKind.Replenish => PettyReplenishType,
        _ => PettyCountType
    };

    /// <summary>
    /// A voucher as amounts by role. A spend is the expense (less reclaimed VAT), the VAT and the float's credit; a replenishment is the float and where the money came from; a count's
    /// difference is signed (over is positive, short is negative) and the same on both roles, so a short count takes the other side of each rule.
    /// </summary>
    public static IReadOnlyList<PostingLine> VoucherLines(PettyCashVoucher voucher, IReadOnlyCollection<ExpenseCategory> categories)
    {
        switch (voucher.Kind)
        {
            case VoucherKind.Spend:
                var reclaimed = categories.FirstOrDefault(c => c.Code == voucher.CategoryCode)?.VatReclaimable == true;
                var vat = reclaimed ? voucher.VatAmount : 0m;
                var lines = new List<PostingLine> { new(ExpenseRole(voucher.CategoryCode ?? ""), voucher.Amount - vat) };
                if (vat != 0) lines.Add(new PostingLine(VatRole, vat));
                lines.Add(new PostingLine(FloatRole, voucher.Amount));
                return lines;
            case VoucherKind.Replenish:
                return [new(FloatRole, voucher.Amount), new(SourceRole(voucher.PaidFrom ?? "cash"), voucher.Amount)];
            default:
                return [new(FloatRole, voucher.Effect), new(DifferenceRole, voucher.Effect)];
        }
    }

    /// <summary>Publishes a voucher's request at its current send number; nothing for a count that found no difference.</summary>
    public static void Send(IIntegrationEvents events, PettyCashFloat petty, PettyCashVoucher voucher, IReadOnlyCollection<ExpenseCategory> categories)
    {
        if (voucher.Amount == 0) return;
        events.Publish(ExpensesEvents.PostingRequested,
            new PostingRequested(new DocumentRef(SourceModule, TypeOf(voucher), IdOf(petty, voucher), voucher.LedgerAttempt), petty.CompanyCode, voucher.Date, petty.Currency,
                VoucherLines(voucher, categories), $"Petty cash {petty.NumberOf(voucher)}"),
            $"{TypeOf(voucher)}:{IdOf(petty, voucher)}");
    }

    /// <summary>Publishes the booked claim's totals per category (for Reporting's dashboard). The platform saves it with the inbox row.</summary>
    public static void PublishPosted(IIntegrationEvents events, ExpenseClaim claim, IReadOnlyCollection<ExpenseCategory> categories) =>
        events.Publish(ExpensesEvents.ClaimPosted,
            new ClaimPosted(claim.CompanyCode, claim.Id, Claims.ClaimWords.Number(claim.Id), claim.LedgerDate, claim.Currency, claim.LedgerEntry ?? "", claim.LedgerAttempt, claim.Total,
                [.. claim.Lines.GroupBy(l => l.CategoryCode).OrderBy(g => g.Key).Select(g => new CategoryAmount(g.Key, g.Sum(l => l.Amount)))],
                ProjectCosts(claim, categories)),
            $"claim-posted:{claim.CompanyCode}:{claim.Id}");

    /// <summary>What each project's lines cost the company: the amount without the VAT that is reclaimed (the same figure as the posting line). Nothing for a claim without projects.</summary>
    public static IReadOnlyList<ProjectAmount> ProjectCosts(ExpenseClaim claim, IReadOnlyCollection<ExpenseCategory> categories) =>
        [.. claim.Lines.Where(l => l.ProjectCode is not null).GroupBy(l => l.ProjectCode!).OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new ProjectAmount(g.Key, g.Sum(l => l.Amount - (categories.FirstOrDefault(c => c.Code == l.CategoryCode)?.VatReclaimable == true ? l.VatAmount : 0m))))
            .Where(p => p.Amount != 0)];

    public static string IdOf(ExpenseClaim claim) => $"{claim.CompanyCode}:{claim.Id}";

    public static string ExpenseRole(string categoryCode) => "expense-" + categoryCode.ToLowerInvariant();

    public static string SourceRole(string paidFrom) => "payment-" + paidFrom;

    /// <summary>The expenses by category (net of reclaimed VAT), the reclaimed VAT, and the whole claim as owed to the employee.</summary>
    public static IReadOnlyList<PostingLine> ClaimLines(ExpenseClaim claim, IReadOnlyCollection<ExpenseCategory> categories)
    {
        var lines = new List<PostingLine>();
        var vat = 0m;
        // One line per category and project: a line that names a project carries it as the posting line's cost centre.
        foreach (var group in claim.Lines.GroupBy(l => (l.CategoryCode, l.ProjectCode)).OrderBy(g => g.Key.CategoryCode).ThenBy(g => g.Key.ProjectCode, StringComparer.Ordinal))
        {
            var reclaimed = categories.FirstOrDefault(c => c.Code == group.Key.CategoryCode)?.VatReclaimable == true;
            var groupVat = reclaimed ? group.Sum(l => l.VatAmount) : 0m;
            var net = group.Sum(l => l.Amount) - groupVat;
            if (net != 0) lines.Add(new PostingLine(ExpenseRole(group.Key.CategoryCode), net, group.Key.ProjectCode));
            vat += groupVat;
        }
        if (vat != 0) lines.Add(new PostingLine(VatRole, vat));
        lines.Add(new PostingLine(PayableRole, claim.Total));
        return lines;
    }

    public static IReadOnlyList<PostingLine> PaymentLines(ExpenseClaim claim) =>
        [new(PayableRole, claim.Total), new(SourceRole(claim.PaidFrom ?? "cash"), claim.Total)];

    public static void SendClaim(IIntegrationEvents events, ExpenseClaim claim, IReadOnlyList<PostingLine> lines, int attempt) =>
        events.Publish(ExpensesEvents.PostingRequested,
            new PostingRequested(new DocumentRef(SourceModule, ClaimType, IdOf(claim), attempt), claim.CompanyCode, claim.LedgerDate, claim.Currency, lines,
                $"Expense claim {ClaimWords.Number(claim.Id)} {claim.EmployeeNumber}"),
            $"{ClaimType}:{IdOf(claim)}");

    public static void SendPayment(IIntegrationEvents events, ExpenseClaim claim, int attempt) =>
        events.Publish(ExpensesEvents.PostingRequested,
            new PostingRequested(new DocumentRef(SourceModule, PaymentType, IdOf(claim), attempt), claim.CompanyCode, claim.PaidOn!.Value, claim.Currency, PaymentLines(claim),
                $"Payment of expense claim {ClaimWords.Number(claim.Id)} {claim.EmployeeNumber}"),
            $"{PaymentType}:{IdOf(claim)}");
}

public sealed record PostClaimCommand(string Company, int Id, int Version) : ICommand<Result<ClaimDto>>;

/// <summary>
/// Asks Finance to book an approved claim (or a refused one again, once the accountant fixed the rule or reopened the period). The request is saved with the claim in one transaction;
/// the answer arrives as an event.
/// </summary>
public sealed class PostClaimHandler(IRepository<ExpenseClaim> claims, IReadRepository<ExpenseCategory> categories, IReadRepository<EmployeeCopy> employees, IAccessScopes access, IIntegrationEvents events)
    : ICommandHandler<PostClaimCommand, Result<ClaimDto>>
{
    public async ValueTask<Result<ClaimDto>> Handle(PostClaimCommand command, CancellationToken ct)
    {
        var company = command.Company.Trim().ToUpperInvariant();
        var claim = await claims.FirstOrDefaultAsync(new Core.ClaimAggregate.ClaimByIdSpec(company, command.Id), ct);
        if (claim is null) return Result<ClaimDto>.NotFound($"There is no claim {ClaimWords.Number(command.Id)} in {command.Company}.");
        if (claim.Version != command.Version) return Result<ClaimDto>.Conflict(Stale.Message($"The claim {ClaimWords.Number(claim.Id)}"));
        if (claim.Status != ClaimStatus.Approved) return Result<ClaimDto>.Conflict("Approve the claim before sending it to Finance.");
        if (claim.LedgerStatus == LedgerStatus.Posted) return Result<ClaimDto>.Conflict("The claim is already booked in Finance.");
        if (claim.LedgerStatus == LedgerStatus.Pending) return Result<ClaimDto>.Conflict("The claim was sent to Finance and is waiting for its answer.");

        var lines = LedgerRequests.ClaimLines(claim, [.. await categories.ListAsync(new CategoriesOfCompanySpec(company), ct)]);
        var attempt = claim.SendToLedger();
        LedgerRequests.SendClaim(events, claim, lines, attempt);
        await claims.UpdateAsync(claim, ct);
        return await new ClaimReader(employees, access).DtoAsync(claim, ct);
    }
}

public sealed record PayClaimCommand(string Company, int Id, int Version, DateOnly PaidOn, string? PaidFrom, string? Reference) : ICommand<Result<ClaimDto>>;

/// <summary>Records the payment to the employee of a claim Finance has booked and asks Finance to book it. Sent again after a refusal.</summary>
public sealed class PayClaimHandler(IRepository<ExpenseClaim> claims, IReadRepository<EmployeeCopy> employees, IAccessScopes access, IIntegrationEvents events, TimeProvider clock)
    : ICommandHandler<PayClaimCommand, Result<ClaimDto>>
{
    public async ValueTask<Result<ClaimDto>> Handle(PayClaimCommand command, CancellationToken ct)
    {
        var claim = await claims.FirstOrDefaultAsync(new Core.ClaimAggregate.ClaimByIdSpec(command.Company.Trim().ToUpperInvariant(), command.Id), ct);
        if (claim is null) return Result<ClaimDto>.NotFound($"There is no claim {ClaimWords.Number(command.Id)} in {command.Company}.");
        if (claim.Version != command.Version) return Result<ClaimDto>.Conflict(Stale.Message($"The claim {ClaimWords.Number(claim.Id)}"));
        if (claim.LedgerStatus != LedgerStatus.Posted) return Result<ClaimDto>.Conflict("Only a claim booked in Finance is paid; send it to Finance first.");
        if (claim.PaymentStatus == LedgerStatus.Posted) return Result<ClaimDto>.Conflict("The claim is already paid.");
        if (claim.PaymentStatus == LedgerStatus.Pending) return Result<ClaimDto>.Conflict("The payment was sent to Finance and is waiting for its answer.");

        var attempt = claim.Pay(command.PaidOn, command.PaidFrom, command.Reference, access.UserId, Core.Rules.LatestDate(clock.GetUtcNow()));
        LedgerRequests.SendPayment(events, claim, attempt);
        await claims.UpdateAsync(claim, ct);
        return await new ClaimReader(employees, access).DtoAsync(claim, ct);
    }
}

/// <summary>One category's total in a booked claim.</summary>
public sealed record CategoryAmount(string CategoryCode, decimal Amount);

/// <summary><c>erp-expenses.claim-posted.v1</c>: a claim booked in Finance, totalled per category. <c>Version</c> is the claim's send number.</summary>
public sealed record ClaimPosted(string CompanyCode, int ClaimId, string Number, DateOnly Date, string Currency, string EntryNumber, int Version, decimal Total, IReadOnlyList<CategoryAmount> Categories,
    IReadOnlyList<ProjectAmount>? Projects = null);

/// <summary>One project's cost in a booked claim (without reclaimed VAT). The code is the Projects module's; this module does not check it.</summary>
public sealed record ProjectAmount(string ProjectCode, decimal Amount);

/// <summary>Takes <c>erp-finance.entry-posted.v1</c>: the entry for a claim, its payment or a petty cash voucher is written. The platform saves with the inbox row.</summary>
public sealed class EntryPostedHandler(IRepository<ExpenseClaim> claims, IRepository<PettyCashFloat> floats, IReadRepository<ExpenseCategory> categories, IIntegrationEvents events) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var answer = envelope.DataAs<EntryPosted>();
        if (LedgerRequests.IsPettyCash(answer.Document?.DocumentType))
        {
            if (await LedgerAnswers.FindFloatAsync(floats, answer.Document, answer.CompanyCode, ct) is { } petty && LedgerAnswers.NumberOf(answer.Document!) is { } number)
                petty.VoucherBooked(number, answer.Document!.Version, answer.EntryNumber);
            return;
        }
        if (await LedgerAnswers.FindAsync(claims, answer.Document, answer.CompanyCode, ct) is not { } claim) return;
        if (answer.Document!.DocumentType == LedgerRequests.ClaimType)
        {
            // Booking the claim also tells Reporting: published here, saved with the inbox row.
            if (claim.LedgerBooked(answer.Document.Version, answer.EntryNumber))
                LedgerRequests.PublishPosted(events, claim, [.. await categories.ListAsync(new CategoriesOfCompanySpec(claim.CompanyCode), ct)]);
        }
        else claim.PaymentBooked(answer.Document.Version, answer.EntryNumber);
    }
}

/// <summary>Takes <c>erp-finance.posting-rejected.v1</c>: Finance refused. The claim, its payment or the voucher shows why and can be sent again.</summary>
public sealed class PostingRejectedHandler(IRepository<ExpenseClaim> claims, IRepository<PettyCashFloat> floats) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var answer = envelope.DataAs<PostingRejected>();
        if (LedgerRequests.IsPettyCash(answer.Document?.DocumentType))
        {
            if (await LedgerAnswers.FindFloatAsync(floats, answer.Document, answer.CompanyCode, ct) is { } petty && LedgerAnswers.NumberOf(answer.Document!) is { } number)
                petty.VoucherRefused(number, answer.Document!.Version, answer.Code, answer.Reason);
            return;
        }
        if (await LedgerAnswers.FindAsync(claims, answer.Document, answer.CompanyCode, ct) is not { } claim) return;
        if (answer.Document!.DocumentType == LedgerRequests.ClaimType) claim.LedgerRefused(answer.Document.Version, answer.Code, answer.Reason);
        else claim.PaymentRefused(answer.Document.Version, answer.Code, answer.Reason);
    }
}

internal static class LedgerAnswers
{
    /// <summary>The claim an answer is about (document id company:number), or null for another module's document, a claim that is gone, or a malformed answer.</summary>
    public static async Task<ExpenseClaim?> FindAsync(IRepository<ExpenseClaim> claims, DocumentRef? reference, string? company, CancellationToken ct)
    {
        if (reference is null || reference.SourceModule != LedgerRequests.SourceModule || string.IsNullOrWhiteSpace(company)) return null;
        if (reference.DocumentType is not (LedgerRequests.ClaimType or LedgerRequests.PaymentType)) return null;
        var parts = reference.DocumentId?.Split(':');
        if (parts is not [var code, var number] || !int.TryParse(number, out var id) || !string.Equals(code, company.Trim(), StringComparison.OrdinalIgnoreCase)) return null;
        return await claims.FirstOrDefaultAsync(new Core.ClaimAggregate.ClaimByIdSpec(code.ToUpperInvariant(), id), ct);
    }

    /// <summary>The float a voucher answer is about (document id company:float:number), or null for anything else.</summary>
    public static async Task<PettyCashFloat?> FindFloatAsync(IRepository<PettyCashFloat> floats, DocumentRef? reference, string? company, CancellationToken ct)
    {
        if (reference is null || reference.SourceModule != LedgerRequests.SourceModule || string.IsNullOrWhiteSpace(company)) return null;
        var parts = reference.DocumentId?.Split(':');
        if (parts is not [var code, var floatCode, _] || !string.Equals(code, company.Trim(), StringComparison.OrdinalIgnoreCase)) return null;
        return await floats.FirstOrDefaultAsync(new FloatByCodeSpec(code.ToUpperInvariant(), floatCode.ToUpperInvariant(), withVouchers: true), ct);
    }

    public static int? NumberOf(DocumentRef reference) => int.TryParse(reference.DocumentId?.Split(':')[^1], out var n) ? n : null;
}
