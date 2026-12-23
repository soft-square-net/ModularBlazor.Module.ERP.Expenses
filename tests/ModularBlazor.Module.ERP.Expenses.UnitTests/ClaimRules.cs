using ModularBlazor.Module.ERP.Expenses.Core.CategoryAggregate;
using ModularBlazor.Module.ERP.Expenses.Core.ClaimAggregate;

namespace ModularBlazor.Module.ERP.Expenses.UnitTests;

public sealed class ClaimRules
{
    private static readonly DateOnly Today = new(2027, 3, 15);
    private static readonly DateTimeOffset Now = new(2027, 3, 15, 9, 0, 0, TimeSpan.Zero);

    private static readonly IReadOnlyCollection<ExpenseCategory> Categories =
    [
        ExpenseCategory.Create("HQ", "TRAVEL", new("Travel", "سفر", false, true)),
        ExpenseCategory.Create("HQ", "MEALS", new("Meals", "وجبات", true, false))
    ];

    private static ExpenseClaim Draft() => ExpenseClaim.Create("hq", "e-001", "EGP", "Cairo trip", "ann", Now);

    private static ClaimLineDetails Line(string category = "TRAVEL", decimal amount = 100m, decimal vat = 14m, string? receipt = null, DateOnly? date = null) =>
        new(date ?? Today, category, "Taxi", amount, vat, receipt);

    private static ExpenseClaim WithLines(params ClaimLineDetails[] lines)
    {
        var claim = Draft();
        claim.Edit("Cairo trip", lines, Categories, Today);
        return claim;
    }

    [Fact]
    public void ANewClaimIsADraftForTheEmployeeInTheCompanysCurrency()
    {
        var c = Draft();

        (c.CompanyCode, c.EmployeeNumber, c.Currency, c.Status, c.CreatedBy, c.Total, c.Version).ShouldBe(("HQ", "E-001", "EGP", ClaimStatus.Draft, "ann", 0m, 0));
    }

    [Fact]
    public void ALineKeepsItsFiguresAndTheTotalIsTheirSum()
    {
        var c = WithLines(Line(amount: 100m), Line(amount: 50.5m, vat: 0m));

        c.Total.ShouldBe(150.5m);
        c.Lines.Select(l => (l.Number, l.CategoryCode, l.Amount)).ShouldBe([(1, "TRAVEL", 100m), (2, "TRAVEL", 50.5m)]);
    }

    [Fact]
    public void EditingReplacesAllTheLines()
    {
        var c = WithLines(Line(), Line());

        c.Edit("Changed", [Line(amount: 7m, vat: 0m)], Categories, Today);

        (c.Purpose, c.Lines.Count, c.Total).ShouldBe(("Changed", 1, 7m));
    }

    [Fact]
    public void ACategoryThatIsNotThereOrIsSwitchedOffIsRefused()
    {
        var off = ExpenseCategory.Create("HQ", "OLD", new("Old", null, false, false));
        off.Update(new("Old", null, false, false), false);

        Should.Throw<DomainException>(() => Draft().Edit("x", [Line("NOPE")], Categories, Today)).Message.ShouldContain("no active category NOPE");
        Should.Throw<DomainException>(() => Draft().Edit("x", [Line("OLD")], [off], Today)).Message.ShouldContain("no active category OLD");
    }

    [Fact]
    public void ACategoryThatNeedsAReceiptRefusesALineWithoutOne()
    {
        Should.Throw<DomainException>(() => WithLines(Line("MEALS"))).Message.ShouldContain("needs a receipt reference");
        WithLines(Line("MEALS", receipt: "R-17")).Lines.Single().ReceiptRef.ShouldBe("R-17");
    }

    [Theory]
    [InlineData(0, 0, "more than zero")]
    [InlineData(-5, 0, "more than zero")]
    [InlineData(100, 101, "VAT is part of the amount")]
    [InlineData(10.123, 0, "at most two decimals")]
    public void AmountsAreCheckedLineByLine(double amount, double vat, string message)
    {
        var ex = Should.Throw<DomainException>(() => WithLines(Line(amount: (decimal)amount, vat: (decimal)vat)));

        ex.Message.ShouldContain("Line 1");
        ex.Message.ShouldContain(message);
    }

    [Fact]
    public void ALineDatedInTheFutureIsRefused() =>
        Should.Throw<DomainException>(() => WithLines(Line(date: Today.AddDays(1)))).Message.ShouldContain("in the future");

    [Fact]
    public void AClaimNeedsAPurposeAndAtMostFiftyLines()
    {
        Should.Throw<DomainException>(() => ExpenseClaim.Create("HQ", "E-001", "EGP", "  ", "ann", Now)).Message.ShouldContain("what it is for");
        Should.Throw<DomainException>(() => Draft().Edit("x", [.. Enumerable.Repeat(Line(), 51)], Categories, Today)).Message.ShouldContain("at most 50");
    }

    [Fact]
    public void SubmittingNeedsALine() =>
        Should.Throw<DomainException>(() => Draft().Submit("ann", Now)).Message.ShouldContain("at least one line");

    [Fact]
    public void ASubmittedClaimIsLockedAgainstEdits()
    {
        var c = WithLines(Line());
        c.Submit("ann", Now);

        Should.Throw<DomainException>(() => c.Edit("x", [Line()], Categories, Today)).Message.ShouldContain("Only a draft");
    }

    [Fact]
    public void ThePersonWhoSubmittedCannotApproveOrReject()
    {
        var c = WithLines(Line());
        c.Submit("ann", Now);

        Should.Throw<DomainException>(() => c.Approve("ann", Now)).Message.ShouldContain("cannot approve");
        Should.Throw<DomainException>(() => c.Reject("no", "ann", Now)).Message.ShouldContain("cannot reject");
        c.Status.ShouldBe(ClaimStatus.Submitted);
    }

    [Fact]
    public void AnotherPersonApprovesAndTheClaimIsLocked()
    {
        var c = WithLines(Line());
        c.Submit("ann", Now);

        c.Approve("bob", Now.AddHours(1));

        (c.Status, c.DecidedBy, c.DecidedAt).ShouldBe((ClaimStatus.Approved, "bob", Now.AddHours(1)));
        Should.Throw<DomainException>(() => c.Reopen()).Message.ShouldContain("Only a rejected");
        Should.Throw<DomainException>(() => c.EnsureDeletable());
    }

    [Fact]
    public void ARejectionNeedsAReasonAndMayBeReopenedAndSubmittedAgain()
    {
        var c = WithLines(Line());
        c.Submit("ann", Now);
        Should.Throw<DomainException>(() => c.Reject("  ", "bob", Now)).Message.ShouldContain("needs a reason");

        c.Reject("No receipt attached", "bob", Now);
        (c.Status, c.RejectedReason).ShouldBe((ClaimStatus.Rejected, "No receipt attached"));

        c.Reopen();
        (c.Status, c.SubmittedBy, c.DecidedBy).ShouldBe((ClaimStatus.Draft, null, null));
        c.Submit("cara", Now);
        (c.Status, c.SubmittedBy, c.RejectedReason).ShouldBe((ClaimStatus.Submitted, "cara", null));
    }

    [Fact]
    public void OnlyADraftIsDeletable()
    {
        var c = WithLines(Line());
        c.EnsureDeletable();
        c.Submit("ann", Now);

        Should.Throw<DomainException>(() => c.EnsureDeletable());
    }
}
