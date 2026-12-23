using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Expenses.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.Expenses.UseCases;
using ModularBlazor.Module.ERP.Expenses.UseCases.Employees;

namespace ModularBlazor.Module.ERP.Expenses.IntegrationTests.Data;

/// <summary>The employee copy on a real PostgreSQL built by the module's migrations.</summary>
public sealed class EmployeeCopyTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static IntegrationEnvelope Envelope(EmployeeChanged e) =>
        new(Guid.NewGuid(), ExpensesEvents.EmployeeChanged, "copy", "employee:" + e.Number, DateTimeOffset.UnixEpoch, "test", "erp-hr",
            System.Text.Json.JsonSerializer.SerializeToElement(e, IntegrationEnvelope.JsonOptions));

    private async Task HandleAsync(Infrastructure.Data.ExpensesDbContext context, EmployeeChanged e)
    {
        // The platform saves with the inbox row; the test saves in its place.
        await new EmployeeChangedHandler(new EfRepository<EmployeeCopy>(context)).HandleAsync(Envelope(e), Ct);
        await context.SaveChangesAsync(Ct);
    }

    private static EmployeeChanged Change(string number, string status, int version) =>
        new("HQ", number, "Sara Ali", "سارة علي", status, new DateOnly(2025, 1, 1), null, version);

    [Fact]
    public async Task AnEmployeeHRSaysIsKeptAndANewerVersionReplacesIt()
    {
        await using var context = database.For("emp1");

        await HandleAsync(context, Change("e-001", "active", 1));
        await HandleAsync(context, Change("E-001", "left", 3));
        await HandleAsync(context, Change("E-001", "active", 2));

        await using var read = database.For("emp1");
        var copy = await read.Employees.SingleAsync(Ct);
        (copy.CompanyCode, copy.Number, copy.Status, copy.SourceVersion).ShouldBe(("HQ", "E-001", "left", 3));
    }

    [Fact]
    public async Task TenantsDoNotSeeEachOthersEmployees()
    {
        await using (var a = database.For("emp2a"))
            await HandleAsync(a, Change("E-001", "active", 1));

        await using var b = database.For("emp2b");
        (await b.Employees.CountAsync(Ct)).ShouldBe(0);
    }
}
