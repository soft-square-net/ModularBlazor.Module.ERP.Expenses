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

/// <summary>What is typed on one line of a claim.</summary>
public sealed record ClaimLineDetails(DateOnly Date, string? CategoryCode, string? Description, decimal Amount, decimal VatAmount, string? ReceiptRef);

/// <summary>One expense on a claim. <c>Amount</c> is what was paid, VAT included; <c>VatAmount</c> is the VAT part of it.</summary>
public sealed class ClaimLine
{
    private ClaimLine() { } // EF Core

    internal ClaimLine(int number, ClaimLineDetails d, string categoryCode) =>
        (Number, Date, CategoryCode, Description, Amount, VatAmount, ReceiptRef) =
        (number, d.Date, categoryCode, Rules.Text(d.Description, Rules.DescriptionMaxLength, "description"), d.Amount, d.VatAmount, Rules.Text(d.ReceiptRef, Rules.ReceiptMaxLength, "receipt reference"));

    public int Id { get; private set; }
    public int Number { get; private set; }
    public DateOnly Date { get; private set; }
    public string CategoryCode { get; private set; } = "";
    public string? Description { get; private set; }
    public decimal Amount { get; private set; }
    public decimal VatAmount { get; private set; }
    public string? ReceiptRef { get; private set; }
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
    public ClaimsOfCompanySpec(string company, ClaimStatus? status, string? employee, string? createdBy, int? skip = null, int? take = null)
    {
        Query.Where(c => c.CompanyCode == company);
        if (status is { } s) Query.Where(c => c.Status == s);
        if (employee is not null) Query.Where(c => c.EmployeeNumber == employee);
        if (createdBy is not null) Query.Where(c => c.CreatedBy == createdBy);
        if (skip is null) return;
        Query.Include(c => c.Lines).OrderByDescending(c => c.Id).Skip(skip.Value).Take(take ?? 50).AsNoTracking();
    }
}
