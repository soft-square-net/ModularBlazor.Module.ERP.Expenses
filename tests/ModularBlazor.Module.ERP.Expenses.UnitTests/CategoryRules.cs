using ModularBlazor.Module.ERP.Expenses.Core.CategoryAggregate;

namespace ModularBlazor.Module.ERP.Expenses.UnitTests;

public sealed class CategoryRules
{
    [Fact]
    public void ACategoryKeepsItsDetailsAndTakesTheOtherLanguageForAMissingName()
    {
        var c = ExpenseCategory.Create(" hq ", "travel", new("Travel", null, true, true));

        (c.CompanyCode, c.Code, c.NameEn, c.NameAr, c.ReceiptRequired, c.VatReclaimable, c.IsActive, c.Version).ShouldBe(("HQ", "TRAVEL", "Travel", "Travel", true, true, true, 0));
    }

    [Theory]
    [InlineData("")]
    [InlineData("has space")]
    [InlineData("عربي")]
    [InlineData("WAY-TOO-LONG-FOR-A-CODE")]
    public void ACodeIsEnglishLettersDigitsAndHyphens(string code) =>
        Should.Throw<DomainException>(() => ExpenseCategory.Create("HQ", code, new("Travel", null, false, false)));

    [Fact]
    public void ANameIsNeeded() =>
        Should.Throw<DomainException>(() => ExpenseCategory.Create("HQ", "X", new(" ", null, false, false)));

    [Fact]
    public void AnUpdateChangesTheDetailsAndRaisesTheVersion()
    {
        var c = ExpenseCategory.Create("HQ", "TRAVEL", new("Travel", "سفر", false, false));

        c.Update(new("Trips", "رحلات", true, true), false);

        (c.NameEn, c.NameAr, c.ReceiptRequired, c.VatReclaimable, c.IsActive, c.Version).ShouldBe(("Trips", "رحلات", true, true, false, 1));
    }
}
