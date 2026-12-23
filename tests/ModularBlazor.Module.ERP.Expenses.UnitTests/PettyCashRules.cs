using ModularBlazor.Module.ERP.Expenses.Core.CategoryAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.ClaimAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.PettyCashAggregate;
using ModularBlazor.Module.ERP.Expenses.UseCases.Ledger;

namespace ModularBlazor.Module.ERP.Expenses.UnitTests;

public sealed class PettyCashRules
{
    private static readonly DateOnly Today = new(2027, 3, 15);
    private static readonly DateTimeOffset Now = new(2027, 3, 15, 9, 0, 0, TimeSpan.Zero);

    private static readonly List<ExpenseCategory> Categories =
    [
        ExpenseCategory.Create("HQ", "TRAVEL", new("Travel", "سفر", false, true)),
        ExpenseCategory.Create("HQ", "MEALS", new("Meals", "وجبات", true, false))
    ];

    private static PettyCashFloat Float(decimal limit = 1_000m, decimal fill = 1_000m)
    {
        var item = PettyCashFloat.Create("hq", "cash-1", "EGP", new("Main safe", "الخزينة", "e-001", limit));
        if (fill > 0) item.Replenish(fill, Today, "bank", null, Today, "ann", Now);
        return item;
    }

    private static SpendDetails Spend(decimal amount = 100m, decimal vat = 14m, string category = "TRAVEL", string? receipt = null) =>
        new(Today, category, "Taxi", amount, vat, receipt);

    [Fact]
    public void AFloatHasACodeACustodianAndAPositiveLimit()
    {
        var item = PettyCashFloat.Create("hq", "cash-1", "EGP", new("Main safe", null, "e-001", 500m));

        (item.CompanyCode, item.Code, item.CustodianNumber, item.Limit, item.Balance, item.IsActive).ShouldBe(("HQ", "CASH-1", "E-001", 500m, 0m, true));
        Should.Throw<DomainException>(() => PettyCashFloat.Create("hq", "c", "EGP", new("A", null, "e-001", 0m))).Message.ShouldContain("limit");
    }

    [Fact]
    public void AFloatIsFilledUpToItsLimitAndNotAbove()
    {
        var item = Float(1_000m, 0m);

        item.Replenish(null, Today, "cash", null, Today, "ann", Now).Amount.ShouldBe(1_000m);
        Should.Throw<DomainException>(() => item.Replenish(null, Today, "cash", null, Today, "ann", Now)).Message.ShouldContain("already at its limit");
        item.Spend(Spend(300m, 0m), Categories, Today, "ann", Now);
        Should.Throw<DomainException>(() => item.Replenish(400m, Today, "cash", null, Today, "ann", Now)).Message.ShouldContain("at most 300.00");
        item.Replenish(null, Today, "bank", "T-1", Today, "ann", Now).Amount.ShouldBe(300m);
        item.Balance.ShouldBe(1_000m);
    }

    [Fact]
    public void ReplenishingNeedsCashOrBankAndAPastDate()
    {
        var item = Float(1_000m, 0m);

        Should.Throw<DomainException>(() => item.Replenish(100m, Today, "cheque", null, Today, "ann", Now)).Message.ShouldContain("cash or bank");
        Should.Throw<DomainException>(() => item.Replenish(100m, Today.AddDays(1), "cash", null, Today, "ann", Now)).Message.ShouldContain("future");
    }

    [Fact]
    public void SpendingIsNeverMoreThanTheBalanceAndNeedsAnActiveCategoryAndAReceiptWhereRequired()
    {
        var item = Float(1_000m, 200m);

        Should.Throw<DomainException>(() => item.Spend(Spend(250m), Categories, Today, "ann", Now)).Message.ShouldContain("holds 200.00");
        Should.Throw<DomainException>(() => item.Spend(Spend(category: "OTHER"), Categories, Today, "ann", Now)).Message.ShouldContain("no active category");
        Should.Throw<DomainException>(() => item.Spend(Spend(category: "MEALS"), Categories, Today, "ann", Now)).Message.ShouldContain("receipt");
        Should.Throw<DomainException>(() => item.Spend(Spend(100m, 150m), Categories, Today, "ann", Now)).Message.ShouldContain("VAT");
        Should.Throw<DomainException>(() => item.Spend(Spend(0m, 0m), Categories, Today, "ann", Now)).Message.ShouldContain("more than zero");
        item.Balance.ShouldBe(200m);
        var voucher = item.Spend(Spend(category: "MEALS", receipt: "R-9"), Categories, Today, "ann", Now);
        (voucher.Effect, voucher.BalanceAfter, item.Balance, item.NumberOf(voucher)).ShouldBe((-100m, 100m, 100m, "CASH-1-0002"));
    }

    [Fact]
    public void ACountMakesTheBalanceWhatWasCountedAndBooksTheDifference()
    {
        var item = Float(1_000m, 500m);

        var short_ = item.Count(470m, Today, Today, "ann", Now);
        var over = item.Count(480m, Today, Today, "ann", Now);
        var even = item.Count(480m, Today, Today, "ann", Now);

        (short_.Effect, short_.Amount, short_.Counted, short_.LedgerStatus).ShouldBe((-30m, 30m, 470m, LedgerStatus.Pending));
        (over.Effect, over.LedgerStatus, item.Balance).ShouldBe((10m, LedgerStatus.Pending, 480m));
        (even.Amount, even.LedgerStatus).ShouldBe((0m, LedgerStatus.None));
    }

    [Fact]
    public void ASwitchedOffFloatTakesNoVouchersAndIsOnlySwitchedOffEmpty()
    {
        var item = Float(1_000m, 100m);
        var details = new FloatDetails("Main safe", "الخزينة", "e-001", 1_000m);

        Should.Throw<DomainException>(() => item.Update(details, false)).Message.ShouldContain("counted and emptied");
        item.Spend(Spend(100m, 0m), Categories, Today, "ann", Now);
        item.Update(details, false);
        Should.Throw<DomainException>(() => item.Replenish(10m, Today, "cash", null, Today, "ann", Now)).Message.ShouldContain("switched off");
    }

    [Fact]
    public void AnAnswerBooksOrRefusesOnlyTheLatestSendOfAVoucher()
    {
        var item = Float(1_000m, 0m);
        var v = item.Replenish(100m, Today, "cash", null, Today, "ann", Now);

        item.VoucherRefused(v.Number, 1, "no-rule", "No posting rule").ShouldBeTrue();
        item.Resend(v.Number).LedgerAttempt.ShouldBe(2);
        item.VoucherBooked(v.Number, 1, "JE-OLD").ShouldBeFalse();
        item.VoucherBooked(v.Number, 2, "JE-3").ShouldBeTrue();

        (v.LedgerStatus, v.LedgerEntry).ShouldBe((LedgerStatus.Posted, "JE-3"));
        Should.Throw<DomainException>(() => item.Resend(v.Number)).Message.ShouldContain("Only a voucher Finance refused");
        item.VoucherBooked(99, 1, "JE-4").ShouldBeFalse();
    }

    [Fact]
    public void FinancesAnswerLeavesTheVersionAloneSoTheNextClickIsNotRefused()
    {
        var item = Float(1_000m, 0m);
        var v = item.Replenish(100m, Today, "cash", null, Today, "ann", Now);
        var before = item.Version;

        item.VoucherBooked(v.Number, 1, "JE-1").ShouldBeTrue();
        item.Version.ShouldBe(before);

        var w = item.Replenish(50m, Today, "cash", null, Today, "ann", Now);
        item.VoucherRefused(w.Number, 1, "no-rule", "No posting rule").ShouldBeTrue();
        item.Version.ShouldBe(before + 1);
    }

    [Fact]
    public void ThePeopleEastOfUtcMayEnterTheirOwnToday()
    {
        var late = new DateTimeOffset(2026, 12, 23, 22, 30, 0, TimeSpan.Zero);
        Core.Rules.LatestDate(late).ShouldBe(new DateOnly(2026, 12, 24));
        Core.Rules.LatestDate(late.AddDays(1)).ShouldBe(new DateOnly(2026, 12, 25));
    }

    [Fact]
    public void AVouchersEntryIsAmountsByRoleAndAShortCountTakesTheOtherSide()
    {
        var item = Float(1_000m, 500m);
        var spend = item.Spend(Spend(114m, 14m), Categories, Today, "ann", Now);
        var put = item.Replenish(50m, Today, "bank", null, Today, "ann", Now);
        var count = item.Count(400m, Today, Today, "ann", Now);   // 500 - 114 + 50 = 436 held; 36 short

        LedgerRequests.VoucherLines(spend, Categories).Select(l => (l.Role, l.Amount)).ToArray().ShouldBe([("expense-travel", 100m), ("input-vat", 14m), ("petty-cash-float", 114m)]);
        LedgerRequests.VoucherLines(put, Categories).Select(l => (l.Role, l.Amount)).ToArray().ShouldBe([("petty-cash-float", 50m), ("payment-bank", 50m)]);
        LedgerRequests.VoucherLines(count, Categories).Select(l => (l.Role, l.Amount)).ToArray().ShouldBe([("petty-cash-float", -36m), ("petty-cash-difference", -36m)]);
        LedgerRequests.TypeOf(spend).ShouldBe("petty-cash-expense");
        LedgerRequests.TypeOf(put).ShouldBe("petty-cash-replenish");
        LedgerRequests.TypeOf(count).ShouldBe("petty-cash-count");
    }
}
