using ModularBlazor.Module.ERP.Expenses.Core.CategoryAggregate;

namespace ModularBlazor.Module.ERP.Expenses.Core.ClaimAggregate;

public enum ClaimStatus
{
    /// <summary>Being written; the claimant may change it.</summary>
    Draft,

    /// <summary>Handed in and waiting for a second person.</summary>
    Submitted,

    /// <summary>Approved by someone other than the person who submitted it; locked.</summary>
    Approved,

    /// <summary>Turned down with a reason; may be reopened as a draft.</summary>
    Rejected
}

/// <summary>Where a request to Finance stands.</summary>
public enum LedgerStatus
{
    /// <summary>Not sent.</summary>
    None,

    /// <summary>Sent; waiting for Finance's answer.</summary>
    Pending,

    /// <summary>Finance wrote the entry.</summary>
    Posted,

    /// <summary>Finance refused (no posting rule, period closed); can be sent again.</summary>
    Rejected
}

/// <summary>What is typed on one line of a claim.</summary>
public sealed record ClaimLineDetails(DateOnly Date, string? CategoryCode, string? Description, decimal Amount, decimal VatAmount, string? ReceiptRef, string? ProjectCode = null);

/// <summary>One expense on a claim. <c>Amount</c> is what was paid, VAT included; <c>VatAmount</c> is the VAT part of it.</summary>
public sealed class ClaimLine
{
    private ClaimLine() { } // EF Core

    internal ClaimLine(int number, ClaimLineDetails d, string categoryCode) =>
        (Number, Date, CategoryCode, Description, Amount, VatAmount, ReceiptRef, ProjectCode) =
        (number, d.Date, categoryCode, Rules.Text(d.Description, Rules.DescriptionMaxLength, "description"), d.Amount, d.VatAmount, Rules.Text(d.ReceiptRef, Rules.ReceiptMaxLength, "receipt reference"),
         string.IsNullOrWhiteSpace(d.ProjectCode) ? null : Rules.Code(d.ProjectCode, Rules.ProjectCodeMaxLength));

    public int Id { get; private set; }
    public int Number { get; private set; }
    public DateOnly Date { get; private set; }
    public string CategoryCode { get; private set; } = "";
    public string? Description { get; private set; }
    public decimal Amount { get; private set; }
    public decimal VatAmount { get; private set; }
    public string? ReceiptRef { get; private set; }

    /// <summary>The Projects module's project this cost belongs to; this module keeps only the code and does not check it.</summary>
    public string? ProjectCode { get; private set; }
}

/// <summary>
/// An employee's expense claim: lines of what was paid out of their pocket, in the company's currency. Draft, Submitted, then Approved by someone other than
/// the person who submitted it (or Rejected with a reason, which may be reopened). Approved is locked. Slice X2 adds payment and the entry in Finance.
/// </summary>
public sealed class ExpenseClaim : AggregateRoot<int>, ITenantOwned
{
    public const int MaxLines = 50;

    private readonly List<ClaimLine> _lines = [];

    private ExpenseClaim() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string EmployeeNumber { get; private set; } = "";
    public string Currency { get; private set; } = "";
    public string Purpose { get; private set; } = "";
    public ClaimStatus Status { get; private set; }
    public IReadOnlyList<ClaimLine> Lines => _lines;
    public decimal Total => _lines.Sum(l => l.Amount);

    public DateTimeOffset CreatedAt { get; private set; }
    public string? CreatedBy { get; private set; }
    public DateTimeOffset? SubmittedAt { get; private set; }
    public string? SubmittedBy { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public string? DecidedBy { get; private set; }

    /// <summary>Why a rejected claim was turned down.</summary>
    public string? RejectedReason { get; private set; }

    /// <summary>The claim's entry in Finance (document type <c>expense-claim</c>): the expenses against what is owed to the employee.</summary>
    public LedgerStatus LedgerStatus { get; private set; }

    public int LedgerAttempt { get; private set; }
    public string? LedgerEntry { get; private set; }
    public string? LedgerCode { get; private set; }
    public string? LedgerReason { get; private set; }

    /// <summary>The payment to the employee and its entry in Finance (document type <c>expense-payment</c>).</summary>
    public LedgerStatus PaymentStatus { get; private set; }

    public int PaymentAttempt { get; private set; }
    public string? PaymentEntry { get; private set; }
    public string? PaymentCode { get; private set; }
    public string? PaymentReason { get; private set; }
    public DateOnly? PaidOn { get; private set; }

    /// <summary>"cash" or "bank": where the money came from.</summary>
    public string? PaidFrom { get; private set; }

    public string? PaymentReference { get; private set; }
    public string? PaidBy { get; private set; }

    public bool IsPaid => PaymentStatus == LedgerStatus.Posted;

    public int Version { get; private set; }

    public static ExpenseClaim Create(string companyCode, string employeeNumber, string currency, string? purpose, string? user, DateTimeOffset at)
    {
        var claim = new ExpenseClaim
        {
            CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength), EmployeeNumber = Rules.Code(employeeNumber, 20), Currency = currency,
            CreatedAt = at, CreatedBy = Rules.Text(user, 100, "user")
        };
        claim.Purpose = Rules.Purpose(purpose);
        return claim;
    }

    /// <summary>Changes a draft: its purpose and all its lines. Each line's category must be one of <paramref name="categories"/> (active ones of the company); no date is after <paramref name="today"/>.</summary>
    public void Edit(string? purpose, IReadOnlyList<ClaimLineDetails> lines, IReadOnlyCollection<ExpenseCategory> categories, DateOnly today)
    {
        if (Status != ClaimStatus.Draft) throw new DomainException("Only a draft claim can be changed.");
        if (lines.Count > MaxLines) throw new DomainException($"A claim has at most {MaxLines} lines.");
        var purposeText = Rules.Purpose(purpose);
        var built = new List<ClaimLine>();
        foreach (var (line, index) in lines.Select((l, i) => (l, i + 1)))
        {
            var code = Rules.Code(line.CategoryCode);
            var category = categories.FirstOrDefault(c => c.Code == code && c.IsActive)
                ?? throw new DomainException($"Line {index}: there is no active category {code}.");
            if (line.Date > today) throw new DomainException($"Line {index}: the date is in the future.");
            if (line.Amount <= 0) throw new DomainException($"Line {index}: the amount is more than zero.");
            Rules.Money(line.Amount, $"amount of line {index}");
            Rules.Money(line.VatAmount, $"VAT of line {index}");
            if (line.VatAmount > line.Amount) throw new DomainException($"Line {index}: the VAT is part of the amount, so it cannot be more.");
            if (category.ReceiptRequired && string.IsNullOrWhiteSpace(line.ReceiptRef))
                throw new DomainException($"Line {index}: the category {code} needs a receipt reference.");
            built.Add(new ClaimLine(index, line, code));
        }
        Purpose = purposeText;
        _lines.Clear();
        _lines.AddRange(built);
        Version++;
    }

    public void Submit(string? user, DateTimeOffset at)
    {
        if (Status != ClaimStatus.Draft) throw new DomainException("Only a draft claim is submitted.");
        if (_lines.Count == 0) throw new DomainException("A claim needs at least one line.");
        (Status, SubmittedAt, SubmittedBy, RejectedReason) = (ClaimStatus.Submitted, at, Rules.Text(user, 100, "user"), null);
        Version++;
    }

    /// <summary>The person who submitted the claim cannot approve it.</summary>
    public void Approve(string? user, DateTimeOffset at)
    {
        if (Status != ClaimStatus.Submitted) throw new DomainException("Only a submitted claim is approved.");
        if (user is not null && user == SubmittedBy) throw new DomainException("The person who submitted the claim cannot approve it.");
        (Status, DecidedAt, DecidedBy) = (ClaimStatus.Approved, at, Rules.Text(user, 100, "user"));
        Version++;
    }

    public void Reject(string? reason, string? user, DateTimeOffset at)
    {
        if (Status != ClaimStatus.Submitted) throw new DomainException("Only a submitted claim is rejected.");
        if (user is not null && user == SubmittedBy) throw new DomainException("The person who submitted the claim cannot reject it.");
        var text = Rules.Text(reason, Rules.ReasonMaxLength, "reason") ?? throw new DomainException("A rejection needs a reason.");
        (Status, DecidedAt, DecidedBy, RejectedReason) = (ClaimStatus.Rejected, at, Rules.Text(user, 100, "user"), text);
        Version++;
    }

    /// <summary>A rejected claim goes back to a draft to be corrected and submitted again.</summary>
    public void Reopen()
    {
        if (Status != ClaimStatus.Rejected) throw new DomainException("Only a rejected claim is reopened.");
        (Status, SubmittedAt, SubmittedBy, DecidedAt, DecidedBy) = (ClaimStatus.Draft, null, null, null, null);
        Version++;
    }

    /// <summary>The date the claim's entry is booked on: the day it was approved.</summary>
    public DateOnly LedgerDate => DateOnly.FromDateTime((DecidedAt ?? CreatedAt).UtcDateTime);

    /// <summary>The claim is about to be sent to Finance. Returns the send number.</summary>
    public int SendToLedger()
    {
        if (Status != ClaimStatus.Approved) throw new DomainException("Only an approved claim is sent to Finance.");
        if (LedgerStatus == LedgerStatus.Posted) throw new DomainException("The claim is already booked in Finance.");
        if (LedgerStatus == LedgerStatus.Pending) throw new DomainException("The claim was sent to Finance and is waiting for its answer.");
        LedgerAttempt++;
        (LedgerStatus, LedgerEntry, LedgerCode, LedgerReason) = (LedgerStatus.Pending, null, null, null);
        Version++;
        return LedgerAttempt;
    }

    /// <summary>Finance's answer to send number <paramref name="attempt"/>. False: an answer to an older send, ignored.</summary>
    public bool LedgerBooked(int attempt, string entryNumber)
    {
        if (attempt != LedgerAttempt || LedgerStatus != LedgerStatus.Pending) return false;
        (LedgerStatus, LedgerEntry, LedgerCode, LedgerReason) = (LedgerStatus.Posted, Limit(entryNumber, 50), null, null);
        Version++;
        return true;
    }

    public bool LedgerRefused(int attempt, string code, string reason)
    {
        if (attempt != LedgerAttempt || LedgerStatus != LedgerStatus.Pending) return false;
        (LedgerStatus, LedgerEntry, LedgerCode, LedgerReason) = (LedgerStatus.Rejected, null, Limit(code, 50), Limit(reason, 500));
        Version++;
        return true;
    }

    /// <summary>
    /// Records the payment to the employee and asks Finance to book it. Only a claim Finance has booked is paid; the day is not before the approval and not after
    /// <paramref name="today"/>; the money came from <c>cash</c> or <c>bank</c>. Returns the send number.
    /// </summary>
    public int Pay(DateOnly paidOn, string? from, string? reference, string? user, DateOnly today)
    {
        if (LedgerStatus != LedgerStatus.Posted) throw new DomainException("Only a claim booked in Finance is paid.");
        if (PaymentStatus == LedgerStatus.Posted) throw new DomainException("The claim is already paid.");
        if (PaymentStatus == LedgerStatus.Pending) throw new DomainException("The payment was sent to Finance and is waiting for its answer.");
        var source = (from ?? "").Trim().ToLowerInvariant();
        if (source is not ("cash" or "bank")) throw new DomainException("The money came from cash or bank.");
        if (paidOn > today) throw new DomainException("The payment date is in the future.");
        if (paidOn < LedgerDate) throw new DomainException("The payment date is before the claim was approved.");
        (PaidOn, PaidFrom, PaymentReference, PaidBy) = (paidOn, source, Rules.Text(reference, Rules.ReceiptMaxLength, "payment reference"), Rules.Text(user, 100, "user"));
        PaymentAttempt++;
        (PaymentStatus, PaymentEntry, PaymentCode, PaymentReason) = (LedgerStatus.Pending, null, null, null);
        Version++;
        return PaymentAttempt;
    }

    public bool PaymentBooked(int attempt, string entryNumber)
    {
        if (attempt != PaymentAttempt || PaymentStatus != LedgerStatus.Pending) return false;
        (PaymentStatus, PaymentEntry, PaymentCode, PaymentReason) = (LedgerStatus.Posted, Limit(entryNumber, 50), null, null);
        Version++;
        return true;
    }

    public bool PaymentRefused(int attempt, string code, string reason)
    {
        if (attempt != PaymentAttempt || PaymentStatus != LedgerStatus.Pending) return false;
        (PaymentStatus, PaymentEntry, PaymentCode, PaymentReason) = (LedgerStatus.Rejected, null, Limit(code, 50), Limit(reason, 500));
        Version++;
        return true;
    }

    private static string Limit(string text, int max) => text.Length <= max ? text : text[..max];

    public void EnsureDeletable()
    {
        if (Status != ClaimStatus.Draft) throw new DomainException("Only a draft claim is deleted; a submitted, approved or rejected claim is kept.");
    }
}

public sealed class ClaimByIdSpec : SingleResultSpecification<ExpenseClaim>
{
    public ClaimByIdSpec(string company, int id, bool withLines = true)
    {
        Query.Where(c => c.CompanyCode == company && c.Id == id);
        if (withLines) Query.Include(c => c.Lines);
    }
}

/// <summary>Claims of a company, newest first, filtered; <c>skip</c> of null (no paging) counts them.</summary>
public sealed class ClaimsOfCompanySpec : Specification<ExpenseClaim>
{
    /// <param name="phase">draft, submitted, rejected, approved (not yet booked in Finance), posted (booked, not paid) or paid; null for all.</param>
    public ClaimsOfCompanySpec(string company, string? phase, string? employee, string? createdBy, int? skip = null, int? take = null)
    {
        Query.Where(c => c.CompanyCode == company);
        switch (phase)
        {
            case "draft": Query.Where(c => c.Status == ClaimStatus.Draft); break;
            case "submitted": Query.Where(c => c.Status == ClaimStatus.Submitted); break;
            case "rejected": Query.Where(c => c.Status == ClaimStatus.Rejected); break;
            case "approved": Query.Where(c => c.Status == ClaimStatus.Approved && c.LedgerStatus != LedgerStatus.Posted); break;
            case "posted": Query.Where(c => c.Status == ClaimStatus.Approved && c.LedgerStatus == LedgerStatus.Posted && c.PaymentStatus != LedgerStatus.Posted); break;
            case "paid": Query.Where(c => c.PaymentStatus == LedgerStatus.Posted); break;
        }
        if (employee is not null) Query.Where(c => c.EmployeeNumber == employee);
        if (createdBy is not null) Query.Where(c => c.CreatedBy == createdBy);
        if (skip is null) return;
        Query.Include(c => c.Lines).OrderByDescending(c => c.Id).Skip(skip.Value).Take(take ?? 50).AsNoTracking();
    }
}

/// <summary>The approved claims of a company decided in a year (UTC), with their lines: what the reports add up.</summary>
public sealed class ApprovedClaimsOfYearSpec : Specification<ExpenseClaim>
{
    public ApprovedClaimsOfYearSpec(string company, int year)
    {
        var from = new DateTimeOffset(year, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var to = from.AddYears(1);
        Query.Where(c => c.CompanyCode == company && c.Status == ClaimStatus.Approved && c.DecidedAt >= from && c.DecidedAt < to).Include(c => c.Lines).AsNoTracking();
    }
}

/// <summary>Claims Finance booked, with their lines, a page at a time (for a replay).</summary>
public sealed class BookedClaimsOfCompanySpec : Specification<ExpenseClaim>
{
    public BookedClaimsOfCompanySpec(string company, int skip, int take) =>
        Query.Where(c => c.CompanyCode == company && c.LedgerStatus == LedgerStatus.Posted).OrderBy(c => c.Id).Include(c => c.Lines).Skip(skip).Take(take).AsNoTracking();
}
