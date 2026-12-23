using ModularBlazor.Module.ERP.Expenses.Core.EmployeeAggregate;

namespace ModularBlazor.Module.ERP.Expenses.UnitTests;

public sealed class EmployeeCopyRules
{
    [Fact]
    public void ACopyKeepsWhatItWasMadeFromAndNormalisesTheKeys()
    {
        var e = EmployeeCopy.Create(" hq ", " e-001 ", "Sara Ali", "سارة علي", "active", null, 1, null, "Newsroom");

        (e.CompanyCode, e.Number, e.NameEn, e.NameAr, e.Status, e.LeftOn, e.SourceVersion, e.DepartmentPath)
            .ShouldBe(("HQ", "E-001", "Sara Ali", "سارة علي", "active", null, 1, "Newsroom"));
    }

    [Fact]
    public void ANewerVersionReplacesTheValues()
    {
        var e = EmployeeCopy.Create("HQ", "E-001", "Sara Ali", "سارة علي", "active", null, 1);

        var changed = e.Apply("Sara Ali", "سارة علي", "left", new DateOnly(2027, 1, 31), 2);

        changed.ShouldBeTrue();
        (e.Status, e.LeftOn, e.SourceVersion).ShouldBe(("left", new DateOnly(2027, 1, 31), 2));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void AnOlderOrTheSameVersionChangesNothing(int version)
    {
        var e = EmployeeCopy.Create("HQ", "E-001", "Sara Ali", "سارة علي", "active", null, 2);

        var changed = e.Apply("Old", "قديم", "left", null, version);

        changed.ShouldBeFalse();
        (e.NameEn, e.Status, e.SourceVersion).ShouldBe(("Sara Ali", "active", 2));
    }
}
