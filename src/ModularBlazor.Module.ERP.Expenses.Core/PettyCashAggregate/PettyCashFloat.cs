using ModularBlazor.Module.ERP.Expenses.Core.CategoryAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.ClaimAggregate;

namespace ModularBlazor.Module.ERP.Expenses.Core.PettyCashAggregate;

public enum VoucherKind
{
    /// <summary>Money paid out of the float for something.</summary>
    Spend,

    /// <summary>Money put in to bring the float back up (to its limit at most).</summary>
    Replenish,

    /// <summary>The custodian counted the cash; any difference is booked.</summary>
    Count
}

/// <summary>What is typed on the float form.</summary>
public sealed record FloatDetails(string? NameEn, string? NameAr, string? CustodianNumber, decimal Limit);

/// <summary>
/// One movement of a float. <c>Amount</c> is what moved (never negative); <c>Effect</c> is its effect on the balance (a spend and a short count are negative).
/// Its entry in Finance follows the same states as a claim's. A voucher is never changed or deleted: a mistake is put right by the next voucher.
/// </summary>
public sealed class PettyCashVoucher
{
    private PettyCashVoucher() { } // EF Core

    internal PettyCashVoucher(int number, VoucherKind kind, DateOnly date, decimal amount, decimal effect, decimal balanceAfter, string? user, DateTimeOffset at)
    {
        (Number, Kind, Date, Amount, Effect, BalanceAfter, CreatedBy, CreatedAt) = (number, kind, date, amount, effect, balanceAfter, Rules.Text(user, 100, "user"), at);
        // A count that found nothing to book is complete on its own.
        (LedgerStatus, LedgerAttempt) = amount == 0 ? (LedgerStatus.None, 0) : (LedgerStatus.Pending, 1);
    }

    public int Id { get; private set; }

    /// <summary>1, 2, 3 within the float.</summary>
    public int Number { get; private set; }

    public VoucherKind Kind { get; private set; }
    public DateOnly Date { get; private set; }
    public decimal Amount { get; private set; }
    public decimal Effect { get; private set; }
    public decimal BalanceAfter { get; private set; }

    public string? CategoryCode { get; internal set; }
    public string? Description { get; internal set; }
    public decimal VatAmount { get; internal set; }
    public string? ReceiptRef { get; internal set; }

    /// <summary>For a replenishment: "cash" or "bank", where the money came from.</summary>
    public string? PaidFrom { get; internal set; }

    public string? Reference { get; internal set; }

    /// <summary>For a count: the cash counted.</summary>
    public decimal? Counted { get; internal set; }

    public LedgerStatus LedgerStatus { get; private set; }
    public int LedgerAttempt { get; private set; }
    public string? LedgerEntry { get; private set; }
    public string? LedgerCode { get; private set; }
    public string? LedgerReason { get; private set; }
    public string? CreatedBy { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    internal void Resend()
    {
        if (LedgerStatus != LedgerStatus.Rejected) throw new DomainException("Only a voucher Finance refused is sent again.");
        LedgerAttempt++;
        (LedgerStatus, LedgerEntry, LedgerCode, LedgerReason) = (LedgerStatus.Pending, null, null, null);
    }

    internal bool Booked(int attempt, string entryNumber)
    {
        if (attempt != LedgerAttempt || LedgerStatus != LedgerStatus.Pending) return false;
        (LedgerStatus, LedgerEntry, LedgerCode, LedgerReason) = (LedgerStatus.Posted, Limit(entryNumber, 50), null, null);
        return true;
    }

    internal bool Refused(int attempt, string code, string reason)
    {
        if (attempt != LedgerAttempt || LedgerStatus != LedgerStatus.Pending) return false;
        (LedgerStatus, LedgerEntry, LedgerCode, LedgerReason) = (LedgerStatus.Rejected, null, Limit(code, 50), Limit(reason, 500));
        return true;
    }

    private static string Limit(string text, int max) => text.Length <= max ? text : text[..max];
}

/// <summary>What is typed on the spend form.</summary>
public sealed record SpendDetails(DateOnly Date, string? CategoryCode, string? Description, decimal Amount, decimal VatAmount, string? ReceiptRef);

/// <summary>
/// A petty cash float of a company: cash kept by a custodian (an employee) up to a limit. The balance moves only by vouchers: spending (never more than the balance),
/// replenishing (never above the limit) and counting (the balance becomes the cash counted; the difference is booked). The module holds no accounts: Finance books each voucher by role.
/// </summary>
public sealed class PettyCashFloat : AggregateRoot<int>, ITenantOwned
{
    private readonly List<PettyCashVoucher> _vouchers = [];

    private PettyCashFloat() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Code { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";
    public string CustodianNumber { get; private set; } = "";
    public string Currency { get; private set; } = "";
    public decimal Limit { get; private set; }
    public decimal Balance { get; private set; }
    public bool IsActive { get; private set; }
    public int LastVoucherNumber { get; private set; }
    public int Version { get; private set; }
    public IReadOnlyList<PettyCashVoucher> Vouchers => _vouchers;

    public static PettyCashFloat Create(string companyCode, string code, string currency, FloatDetails details)
    {
        var item = new PettyCashFloat { CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength), Code = Rules.Code(code), Currency = currency, IsActive = true };
        item.Set(details);
        return item;
    }

    public void Update(FloatDetails details, bool isActive)
    {
        Set(details);
        if (!isActive && Balance != 0) throw new DomainException("A float with cash in it is counted and emptied (spend or return the cash) before it is switched off.");
        IsActive = isActive;
        Version++;
    }

    private void Set(FloatDetails d)
    {
        var (en, ar) = Rules.Names(d.NameEn, d.NameAr);
        var limit = Rules.Money(d.Limit, "limit");
        if (limit <= 0) throw new DomainException("The limit is more than zero.");
        (NameEn, NameAr, CustodianNumber, Limit) = (en, ar, Rules.Code(d.CustodianNumber, 20), limit);
    }

    private void EnsureActive()
    {
        if (!IsActive) throw new DomainException("The float is switched off.");
    }

    private static void EnsureDate(DateOnly date, DateOnly today)
    {
        if (date > today) throw new DomainException("The date is in the future.");
    }

    private PettyCashVoucher Add(VoucherKind kind, DateOnly date, decimal amount, decimal effect, string? user, DateTimeOffset at)
    {
        Balance += effect;
        var voucher = new PettyCashVoucher(++LastVoucherNumber, kind, date, amount, effect, Balance, user, at);
        _vouchers.Add(voucher);
        Version++;
        return voucher;
    }

    /// <summary>Pays something out of the float. Not more than the balance; the category must be one of <paramref name="categories"/> (active ones of the company).</summary>
    public PettyCashVoucher Spend(SpendDetails d, IReadOnlyCollection<ExpenseCategory> categories, DateOnly today, string? user, DateTimeOffset at)
    {
        EnsureActive();
        EnsureDate(d.Date, today);
        var code = Rules.Code(d.CategoryCode);
        var category = categories.FirstOrDefault(c => c.Code == code && c.IsActive) ?? throw new DomainException($"There is no active category {code}.");
        if (d.Amount <= 0) throw new DomainException("The amount is more than zero.");
        Rules.Money(d.Amount, "amount");
        Rules.Money(d.VatAmount, "VAT");
        if (d.VatAmount > d.Amount) throw new DomainException("The VAT is part of the amount, so it cannot be more.");
        if (category.ReceiptRequired && string.IsNullOrWhiteSpace(d.ReceiptRef)) throw new DomainException($"The category {code} needs a receipt reference.");
        if (d.Amount > Balance) throw new DomainException($"The float holds {Balance:0.00}, which is less than {d.Amount:0.00}.");
        var voucher = Add(VoucherKind.Spend, d.Date, d.Amount, -d.Amount, user, at);
        voucher.CategoryCode = code;
        voucher.Description = Rules.Text(d.Description, Rules.DescriptionMaxLength, "description");
        voucher.VatAmount = d.VatAmount;
        voucher.ReceiptRef = Rules.Text(d.ReceiptRef, Rules.ReceiptMaxLength, "receipt reference");
        return voucher;
    }

    /// <summary>Puts money in. <paramref name="amount"/> null means up to the limit. The float never goes above its limit.</summary>
    public PettyCashVoucher Replenish(decimal? amount, DateOnly date, string? from, string? reference, DateOnly today, string? user, DateTimeOffset at)
    {
        EnsureActive();
        EnsureDate(date, today);
        var source = (from ?? "").Trim().ToLowerInvariant();
        if (source is not ("cash" or "bank")) throw new DomainException("The money came from cash or bank.");
        var put = amount ?? Limit - Balance;
        if (put <= 0) throw new DomainException(amount is null ? "The float is already at its limit." : "The amount is more than zero.");
        Rules.Money(put, "amount");
        if (Balance + put > Limit) throw new DomainException($"The float holds {Balance:0.00} of a limit of {Limit:0.00}; at most {Limit - Balance:0.00} can be put in.");
        var voucher = Add(VoucherKind.Replenish, date, put, put, user, at);
        voucher.PaidFrom = source;
        voucher.Reference = Rules.Text(reference, Rules.ReceiptMaxLength, "reference");
        return voucher;
    }

    /// <summary>The custodian counted <paramref name="counted"/>. The balance becomes that; a difference is a voucher to book (over or short).</summary>
    public PettyCashVoucher Count(decimal counted, DateOnly date, DateOnly today, string? user, DateTimeOffset at)
    {
        EnsureActive();
        EnsureDate(date, today);
        Rules.Money(counted, "count");
        var difference = counted - Balance;
        var voucher = Add(VoucherKind.Count, date, Math.Abs(difference), difference, user, at);
        voucher.Counted = counted;
        return voucher;
    }

    public PettyCashVoucher VoucherOf(int number) =>
        _vouchers.FirstOrDefault(v => v.Number == number) ?? throw new DomainException($"There is no voucher {number} in {Code}.");

    /// <summary>A refused voucher is sent to Finance again. Returns it (its attempt is the new send number).</summary>
    public PettyCashVoucher Resend(int number)
    {
        var voucher = VoucherOf(number);
        voucher.Resend();
        Version++;
        return voucher;
    }

    /// <summary>
    /// Finance's answer. It does not change <see cref="Version"/>: the answer only says whether a voucher is booked, and a person working on the float (spending, counting) decides
    /// on its balance and limit, which it leaves as they are. Bumping the version made the next click after a quick answer fail as "changed by someone else".
    /// </summary>
    public bool VoucherBooked(int number, int attempt, string entryNumber) =>
        _vouchers.FirstOrDefault(v => v.Number == number)?.Booked(attempt, entryNumber) ?? false;

    public bool VoucherRefused(int number, int attempt, string code, string reason) =>
        _vouchers.FirstOrDefault(v => v.Number == number)?.Refused(attempt, code, reason) ?? false;

    /// <summary>What people read and say: HQ-CASH-0007.</summary>
    public string NumberOf(PettyCashVoucher voucher) => $"{Code}-{voucher.Number:0000}";
}

public sealed class FloatsOfCompanySpec : Specification<PettyCashFloat>
{
    public FloatsOfCompanySpec(string company) => Query.Where(f => f.CompanyCode == company).OrderBy(f => f.Code);
}

public sealed class FloatByCodeSpec : SingleResultSpecification<PettyCashFloat>
{
    public FloatByCodeSpec(string company, string code, bool withVouchers = false)
    {
        Query.Where(f => f.CompanyCode == company && f.Code == code);
        if (withVouchers) Query.Include(f => f.Vouchers);
    }
}

public sealed class FloatsWithVouchersOfCompanySpec : Specification<PettyCashFloat>
{
    public FloatsWithVouchersOfCompanySpec(string company) => Query.Where(f => f.CompanyCode == company).Include(f => f.Vouchers).AsNoTracking();
}
