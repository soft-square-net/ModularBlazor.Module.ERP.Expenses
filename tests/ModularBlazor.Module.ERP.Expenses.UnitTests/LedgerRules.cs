using ModularBlazor.Module.ERP.Expenses.Core.CategoryAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.ClaimAggregate;
using ModularBlazor.Module.ERP.Expenses.UseCases.Ledger;

namespace ModularBlazor.Module.ERP.Expenses.UnitTests;

public sealed class LedgerRules
{
    private static readonly DateOnly Today = new(2027, 3, 15);
    private static readonly DateTimeOffset Now = new(2027, 3, 15, 9, 0, 0, TimeSpan.Zero);

    private static readonly List<ExpenseCategory> Categories =
    [
        ExpenseCategory.Create("HQ", "TRAVEL", new("Travel", "سفر", false, true)),   // VAT reclaimed
        ExpenseCategory.Create("HQ", "MEALS", new("Meals", "وجبات", false, false))
    ];

    private static ExpenseClaim Approved()
    {
        var claim = ExpenseClaim.Create("HQ", "E-001", "EGP", "Trip", "ann", Now);
        claim.Edit("Trip", [new(Today, "TRAVEL", "Taxi", 114m, 14m, null), new(Today, "TRAVEL", "Train", 228m, 28m, null), new(Today, "MEALS", "Lunch", 80m, 10m, null)], Categories, Today);
        claim.Submit("ann", Now);
        claim.Approve("bob", Now);
        return claim;
    }

    private static ExpenseClaim Posted()
    {
        var claim = Approved();
        claim.LedgerBooked(claim.SendToLedger(), "JE-1");
        return claim;
    }

    [Fact]
    public void TheClaimsEntryHasTheExpensesWithoutReclaimedVatTheVatAndTheWholeAsOwed()
    {
        var lines = LedgerRequests.ClaimLines(Approved(), Categories);

        lines.Select(l => (l.Role, l.Amount)).ToArray().ShouldBe([("expense-meals", 80m), ("expense-travel", 300m), ("input-vat", 42m), ("employee-payable", 422m)]);
        lines.Where(l => l.Role != "employee-payable").Sum(l => l.Amount).ShouldBe(422m);   // what is booked against the payable adds up
    }

    [Fact]
    public void ALineThatNamesAProjectIsItsOwnPostingLineWithTheProjectAsCostCentreAndCountsForTheProject()
    {
        var claim = ExpenseClaim.Create("HQ", "E-001", "EGP", "Trip", "ann", Now);
        claim.Edit("Trip", [new(Today, "TRAVEL", "Taxi", 114m, 14m, null, "web-1"), new(Today, "TRAVEL", "Train", 50m, 0m, null), new(Today, "MEALS", "Lunch", 80m, 10m, null, "WEB-1")], Categories, Today);

        var lines = LedgerRequests.ClaimLines(claim, Categories);

        lines.Select(l => (l.Role, l.Amount, l.CostCentre)).ToArray().ShouldBe(
            [("expense-meals", 80m, "WEB-1"), ("expense-travel", 50m, null), ("expense-travel", 100m, "WEB-1"), ("input-vat", 14m, null), ("employee-payable", 244m, null)]);
        LedgerRequests.ProjectCosts(claim, Categories).ShouldBe([new ProjectAmount("WEB-1", 180m)]);
        Should.Throw<DomainException>(() => ExpenseClaim.Create("HQ", "E-001", "EGP", "Trip", "ann", Now).Edit("x", [new(Today, "TRAVEL", "Taxi", 1m, 0m, null, "bad code!")], Categories, Today)).Message.ShouldContain("A code is 1 to 20");
    }

    [Fact]
    public void AnUnknownCategoryKeepsItsVatInTheExpense()
    {
        var lines = LedgerRequests.ClaimLines(Approved(), []);

        lines.Select(l => l.Role).ShouldBe(["expense-meals", "expense-travel", "employee-payable"]);
        lines.Single(l => l.Role == "expense-travel").Amount.ShouldBe(342m);
    }

    [Fact]
    public void OnlyAnApprovedClaimIsSentAndNotTwice()
    {
        var draft = ExpenseClaim.Create("HQ", "E-001", "EGP", "Trip", "ann", Now);
        Should.Throw<DomainException>(() => draft.SendToLedger()).Message.ShouldContain("Only an approved");

        var claim = Approved();
        var attempt = claim.SendToLedger();

        (attempt, claim.LedgerStatus).ShouldBe((1, LedgerStatus.Pending));
        Should.Throw<DomainException>(() => claim.SendToLedger()).Message.ShouldContain("waiting");
    }

    [Fact]
    public void FinancesAnswerBooksTheClaimOnlyForTheLatestSend()
    {
        var claim = Approved();
        var first = claim.SendToLedger();
        claim.LedgerRefused(first, "no-rule", "No posting rule for employee-payable").ShouldBeTrue();
        var second = claim.SendToLedger();

        claim.LedgerBooked(first, "JE-OLD").ShouldBeFalse();
        claim.LedgerBooked(second, "JE-7").ShouldBeTrue();

        (claim.LedgerStatus, claim.LedgerEntry, claim.LedgerCode, second).ShouldBe((LedgerStatus.Posted, "JE-7", null, 2));
        Should.Throw<DomainException>(() => claim.SendToLedger()).Message.ShouldContain("already booked");
    }

    [Fact]
    public void ARefusalKeepsTheReasonAndAllowsASecondSend()
    {
        var claim = Approved();
        claim.LedgerRefused(claim.SendToLedger(), "no-rule", "No posting rule").ShouldBeTrue();

        (claim.LedgerStatus, claim.LedgerCode, claim.LedgerReason).ShouldBe((LedgerStatus.Rejected, "no-rule", "No posting rule"));
        claim.SendToLedger().ShouldBe(2);
    }

    [Fact]
    public void OnlyABookedClaimIsPaidFromCashOrBankOnADayInRange()
    {
        Should.Throw<DomainException>(() => Approved().Pay(Today, "cash", null, "carl", Today)).Message.ShouldContain("booked in Finance");
        var claim = Posted();

        Should.Throw<DomainException>(() => claim.Pay(Today, "cheque", null, "carl", Today)).Message.ShouldContain("cash or bank");
        Should.Throw<DomainException>(() => claim.Pay(Today.AddDays(1), "cash", null, "carl", Today)).Message.ShouldContain("in the future");
        Should.Throw<DomainException>(() => claim.Pay(Today.AddDays(-1), "cash", null, "carl", Today)).Message.ShouldContain("before the claim was approved");
        claim.PaymentStatus.ShouldBe(LedgerStatus.None);
    }

    [Fact]
    public void ThePaymentIsSentBookedAndThenTheClaimIsPaid()
    {
        var claim = Posted();

        var attempt = claim.Pay(Today, "Bank", " T-55 ", "carl", Today);
        Should.Throw<DomainException>(() => claim.Pay(Today, "cash", null, "carl", Today)).Message.ShouldContain("waiting");
        claim.PaymentBooked(attempt, "JE-2").ShouldBeTrue();

        (claim.PaymentStatus, claim.PaymentEntry, claim.PaidFrom, claim.PaymentReference, claim.PaidBy, claim.IsPaid).ShouldBe((LedgerStatus.Posted, "JE-2", "bank", "T-55", "carl", true));
        Should.Throw<DomainException>(() => claim.Pay(Today, "cash", null, "carl", Today)).Message.ShouldContain("already paid");
        LedgerRequests.PaymentLines(claim).Select(l => (l.Role, l.Amount)).ToArray().ShouldBe([("employee-payable", 422m), ("payment-bank", 422m)]);
    }

    [Fact]
    public void ARefusedPaymentCanBeSentAgainAndAStaleAnswerIsIgnored()
    {
        var claim = Posted();
        var first = claim.Pay(Today, "cash", null, "carl", Today);
        claim.PaymentRefused(first, "closed-period", "The period is closed").ShouldBeTrue();
        var second = claim.Pay(Today, "cash", null, "carl", Today);

        claim.PaymentBooked(first, "JE-OLD").ShouldBeFalse();
        (second, claim.PaymentStatus).ShouldBe((2, LedgerStatus.Pending));
    }

    [Fact]
    public void ThePhaseTellsWhereAnApprovedClaimStands()
    {
        var claim = Approved();
        UseCases.Claims.ClaimWords.Phase(claim).ShouldBe("approved");
        claim.LedgerBooked(claim.SendToLedger(), "JE-1");
        UseCases.Claims.ClaimWords.Phase(claim).ShouldBe("posted");
        claim.PaymentBooked(claim.Pay(Today, "cash", null, null, Today), "JE-2");
        UseCases.Claims.ClaimWords.Phase(claim).ShouldBe("paid");
    }
}
