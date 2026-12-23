using ModularBlazor.Module.ERP.Expenses.Core.EmployeeAggregate;
using soft.square.net.WebApi.Contracts.Messaging;

namespace ModularBlazor.Module.ERP.Expenses.UseCases.Employees;

/// <summary>What this module reads of <c>erp-hr.employee-changed.v1</c>.</summary>
public sealed record EmployeeChanged(string CompanyCode, string Number, string NameEn, string NameAr, string Status, DateOnly HireDate, DateOnly? LeftOn, int Version,
    Guid? DepartmentUnitId = null, string? DepartmentPath = null);

/// <summary>Keeps the employee copy. The platform saves with the inbox row, so the handler never saves; an older version than the copy's is ignored.</summary>
public sealed class EmployeeChangedHandler(IRepository<EmployeeCopy> copies) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var e = envelope.DataAs<EmployeeChanged>();
        var company = e.CompanyCode.Trim().ToUpperInvariant();
        var number = e.Number.Trim().ToUpperInvariant();
        if (await copies.FirstOrDefaultAsync(new EmployeeCopyByNumberSpec(company, number), ct) is { } copy)
            copy.Apply(e.NameEn, e.NameAr, e.Status, e.LeftOn, e.Version, e.DepartmentUnitId, e.DepartmentPath);
        else
            await copies.AddAsync(EmployeeCopy.Create(company, number, e.NameEn, e.NameAr, e.Status, e.LeftOn, e.Version, e.DepartmentUnitId, e.DepartmentPath), ct);
    }
}
