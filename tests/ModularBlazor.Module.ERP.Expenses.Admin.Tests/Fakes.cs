using System.Net;
using System.Text;
using Microsoft.Extensions.Localization;
using soft.square.net.ModularBlazor.Abstractions.MudTail;
using soft.square.net.ModularBlazor.Abstractions.Shell;
using soft.square.net.Share.All.Localization;

namespace ModularBlazor.Module.ERP.Expenses.Admin.Tests;

/// <summary>What every component test registers: the module's texts through the platform's own localizer, a fake API.</summary>
public abstract class ExpensesTestContext : BunitContext
{
    protected FakeApi Api { get; } = new();

    protected ExpensesTestContext()
    {
        // The host's localizer: each assembly's embedded i18n/{culture}.json, keys are the English texts.
        Services.AddSingleton<IStringLocalizerFactory>(new EmbeddedJsonStringLocalizerFactory());
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(Api) { BaseAddress = new Uri("http://localhost/") });
        Services.AddSingleton(factory);
        Services.AddScoped<MudTailRuntime>();
        JSInterop.Mode = JSRuntimeMode.Loose;
        ComponentFactories.AddStub<PageHeader>();
    }

    /// <summary>Runs <paramref name="test"/> with the UI in <paramref name="culture"/>, as a user who chose that language.</summary>
    protected static void InCulture(string culture, Action test)
    {
        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo(culture);
            test();
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }
}

/// <summary>The module's API, answered from memory; every call is recorded.</summary>
public sealed class FakeApi : HttpMessageHandler
{
    public List<(string Method, string Path)> Calls { get; } = [];

    /// <summary>The paths a POST creates something at: answered 201, as the API does.</summary>
    public HashSet<string> Created { get; } = ["/api/erp-expenses/claims/HQ", "/api/erp-expenses/categories/HQ", "/api/erp-expenses/petty/HQ"];

    /// <summary>The body of each call that had one, by "METHOD path".</summary>
    public Dictionary<string, string> Bodies { get; } = [];

    /// <summary>A float of 1000 whose one voucher (a replenishment) is in the given ledger state.</summary>
    public static string Float(decimal balance, string ledger) => $$"""
        { "companyCode": "HQ", "code": "CASH-1", "nameEn": "Main safe", "nameAr": "الخزينة", "custodianNumber": "E-001", "custodianName": "Sara Ali / سارة علي",
          "currency": "EGP", "limit": 1000.00, "balance": {{balance.ToString(System.Globalization.CultureInfo.InvariantCulture)}}, "isActive": true, "version": 3, "voucherCount": 1,
          "vouchers": [ { "number": 1, "text": "CASH-1-0001", "kind": "replenish", "date": "2027-03-15", "amount": 600.00, "effect": 600.00, "balanceAfter": 600.00,
                          "categoryCode": null, "description": null, "vatAmount": 0, "receiptRef": null, "paidFrom": "bank", "reference": null, "counted": null,
                          "ledgerStatus": "{{ledger}}", "ledgerEntry": {{(ledger == "posted" ? "\"JE-1\"" : "null")}}, "ledgerCode": null, "ledgerReason": null,
                          "createdBy": "carl", "createdAt": "2027-03-15T09:00:00+00:00" } ] }
        """;

    public Dictionary<string, string> Answers { get; } = new()
    {
        ["/api/erp-masterdata/companies"] = """
            [ { "code": "HQ", "nameEn": "Nile Press", "nameAr": "دار النيل", "baseCurrency": "EGP" } ]
            """,
        ["/api/erp-expenses/categories/HQ"] = """
            [ { "companyCode": "HQ", "code": "TRAVEL", "nameEn": "Travel", "nameAr": "سفر", "receiptRequired": false, "vatReclaimable": true, "isActive": true, "version": 0 },
              { "companyCode": "HQ", "code": "MEALS", "nameEn": "Meals", "nameAr": "وجبات", "receiptRequired": true, "vatReclaimable": false, "isActive": true, "version": 0 } ]
            """,
        ["/api/erp-expenses/petty/HQ"] = """
            [ { "companyCode": "HQ", "code": "CASH-1", "nameEn": "Main safe", "nameAr": "الخزينة", "custodianNumber": "E-001", "custodianName": "Sara Ali / سارة علي",
                "currency": "EGP", "limit": 1000.00, "balance": 600.00, "isActive": true, "version": 3 } ]
            """,
        ["/api/erp-expenses/petty/HQ/CASH-1"] = Float(600m, "posted"),
        ["POST /api/erp-expenses/petty/HQ/CASH-1/spend"] = Float(486m, "pending"),
        ["POST /api/erp-expenses/petty/HQ/CASH-1/replenish"] = Float(1000m, "pending"),
        ["POST /api/erp-expenses/petty/HQ/CASH-1/count"] = Float(590m, "pending"),
        ["POST /api/erp-expenses/petty/HQ/CASH-1/vouchers/1/resend"] = Float(600m, "pending"),
        ["/api/erp-expenses/reports/HQ/spending"] = """
            { "companyCode": "HQ", "currency": "EGP", "year": 2027, "categories": ["MEALS", "TRAVEL"],
              "months": [ { "month": 1, "claims": 1, "amounts": [40.00, 100.00], "total": 140.00 }, { "month": 2, "claims": 0, "amounts": [0, 0], "total": 0 } ],
              "categoryTotals": [40.00, 100.00], "employees": [ { "employeeNumber": "E-001", "employeeName": "Sara Ali / سارة علي", "claims": 1, "total": 140.00 } ], "claims": 1, "total": 140.00 }
            """,
        ["/api/erp-expenses/reports/HQ/spending/export"] = """{ "fileName": "expenses-HQ-2027.xlsx", "content": "UEsDBA==" }""",
        ["/api/erp-expenses/reports/HQ/floats"] = """
            { "companyCode": "HQ", "currency": "EGP", "limit": 1000.00, "balance": 600.00,
              "floats": [ { "code": "CASH-1", "nameEn": "Main safe", "nameAr": "الخزينة", "custodianNumber": "E-001", "custodianName": "Sara Ali / سارة علي", "limit": 1000.00, "balance": 600.00,
                            "isActive": true, "lastCount": null, "notBooked": 2 } ] }
            """,
        ["/api/erp-expenses/employees/HQ"] = """
            [ { "companyCode": "HQ", "number": "E-001", "nameEn": "Sara Ali", "nameAr": "سارة علي", "status": "active" },
              { "companyCode": "HQ", "number": "E-002", "nameEn": "Omar Hassan", "nameAr": "عمر حسن", "status": "left" } ]
            """,
        ["/api/erp-expenses/claims/HQ"] = """
            { "items": [ { "id": 7, "number": "EX-000007", "companyCode": "HQ", "employeeNumber": "E-001", "employeeName": "Sara Ali / سارة علي", "purpose": "Cairo trip",
                           "status": "draft", "currency": "EGP", "total": 100.00, "lines": 1, "createdAt": "2027-03-15T09:00:00+00:00" } ], "total": 1 }
            """,
        ["POST /api/erp-expenses/claims/HQ"] = Claim("draft"),
        ["/api/erp-expenses/claims/HQ/7"] = Claim("draft"),
        ["POST /api/erp-expenses/claims/HQ/7/submit"] = Claim("submitted"),
        ["POST /api/erp-expenses/claims/HQ/7/post"] = Claim("approved", ledger: "pending"),
        ["POST /api/erp-expenses/claims/HQ/7/pay"] = Claim("posted", ledger: "posted", payment: "pending"),
        ["/api/erp-expenses/dashboard/HQ"] = """
            { "companyCode": "HQ", "nameEn": "Nile Press", "nameAr": "دار النيل", "baseCurrency": "EGP", "generatedAt": "2027-03-15T09:00:00+00:00", "tiles": [] }
            """,
    };

    /// <summary>A claim as the API answers it, in the given status; <paramref name="canDecide"/> is false for the person who submitted it.</summary>
    public static string Claim(string status, bool canDecide = false, string ledger = "none", string payment = "none") => $$"""
        { "id": 7, "number": "EX-000007", "companyCode": "HQ", "employeeNumber": "E-001", "employeeName": "Sara Ali / سارة علي", "purpose": "Cairo trip", "status": "{{status}}",
          "currency": "EGP", "total": 100.00,
          "lines": [ { "number": 1, "date": "2027-03-10", "categoryCode": "TRAVEL", "description": "Taxi", "amount": 100.00, "vatAmount": 14.00, "receiptRef": null } ],
          "createdAt": "2027-03-15T09:00:00+00:00", "createdBy": "ann", "submittedAt": null, "submittedBy": null, "decidedAt": null, "decidedBy": null, "rejectedReason": null,
          "canBeDecidedByMe": {{(canDecide ? "true" : "false")}}, "version": 1,
          "ledgerStatus": "{{ledger}}", "ledgerEntry": {{(ledger == "posted" ? "\"JE-5\"" : "null")}}, "ledgerCode": null, "ledgerReason": null,
          "paymentStatus": "{{payment}}", "paymentEntry": null, "paymentCode": null, "paymentReason": null, "paidOn": null, "paidFrom": null, "paymentReference": null, "paidBy": null }
        """;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath.TrimEnd('/');
        Calls.Add((request.Method.Method, path));
        if (request.Content is { } content) Bodies[$"{request.Method.Method} {path}"] = await content.ReadAsStringAsync(cancellationToken);
        var json = Answers.TryGetValue($"{request.Method.Method} {path}", out var specific) ? specific : Answers.GetValueOrDefault(path);
        return json is not null
            ? new HttpResponseMessage(request.Method == HttpMethod.Post && Created.Contains(path) ? HttpStatusCode.Created : HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") }
            : new HttpResponseMessage(HttpStatusCode.NotFound);
    }
}
