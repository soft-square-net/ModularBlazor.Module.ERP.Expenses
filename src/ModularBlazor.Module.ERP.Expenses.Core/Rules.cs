namespace ModularBlazor.Module.ERP.Expenses.Core;

/// <summary>The checks the aggregates share.</summary>
public static class Rules
{
    /// <summary>
    /// The latest day a document may carry: tomorrow by the server's UTC clock. A person east of UTC (Egypt is UTC+2) is already on the next day for the first hours after
    /// midnight, and the screens offer their own local date, so "today" there would be refused as "in the future".
    /// </summary>
    public static DateOnly LatestDate(DateTimeOffset now) => DateOnly.FromDateTime(now.UtcDateTime).AddDays(1);

    public const int NameMaxLength = 200;
    public const int CompanyCodeMaxLength = 20;
    public const int CodeMaxLength = 20;
    public const int DescriptionMaxLength = 200;
    public const int ReceiptMaxLength = 100;
    public const int ProjectCodeMaxLength = 20;
    public const int ReasonMaxLength = 500;
    public const int PurposeMaxLength = 200;

    /// <summary>A short code people type: English letters, digits and hyphens, upper case.</summary>
    public static string Code(string? code, int maxLength = CodeMaxLength)
    {
        var text = code?.Trim().ToUpperInvariant() ?? "";
        return text.Length > 0 && text.Length <= maxLength && text.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
            ? text
            : throw new DomainException($"A code is 1 to {maxLength} English letters, digits or hyphens.");
    }

    /// <summary>Optional text: trimmed, null when empty, refused when longer than <paramref name="max"/>.</summary>
    public static string? Text(string? text, int max, string what)
    {
        var value = text?.Trim() ?? "";
        if (value.Length == 0) return null;
        return value.Length <= max ? value : throw new DomainException($"A {what} is at most {max} characters.");
    }

    /// <summary>The English and Arabic names; one of them may be left out and takes the other.</summary>
    public static (string En, string Ar) Names(string? nameEn, string? nameAr)
    {
        var en = nameEn?.Trim() ?? "";
        var ar = nameAr?.Trim() ?? "";
        if (en.Length == 0) en = ar;
        if (ar.Length == 0) ar = en;
        if (en.Length == 0) throw new DomainException("A name is needed, in English or Arabic.");
        if (en.Length > NameMaxLength || ar.Length > NameMaxLength)
            throw new DomainException($"A name is at most {NameMaxLength} characters.");
        return (en, ar);
    }

    /// <summary>An amount of money: not negative, at most two decimals, below a trillion.</summary>
    public static decimal Money(decimal amount, string what) =>
        amount >= 0 && amount < 1_000_000_000_000m && amount == decimal.Round(amount, 2)
            ? amount
            : throw new DomainException($"The {what} is an amount with at most two decimals, not negative.");

    /// <summary>What a claim is for: needed, at most 200 characters.</summary>
    public static string Purpose(string? purpose) =>
        Text(purpose, PurposeMaxLength, "purpose") ?? throw new DomainException("A claim says what it is for.");
}
