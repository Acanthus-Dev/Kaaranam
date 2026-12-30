using System.Net;
using Kaaranam.TestApp;
using Kaaranam.Tests.Infrastructure;

namespace Kaaranam.Tests;

/// <summary>One running app for each setup, shared by the tests of a class.</summary>
public sealed class SharedApps : IAsyncLifetime
{
    private readonly Dictionary<Setup, RunningApp> _apps = [];

    public RunningApp this[Setup setup] => _apps[setup];

    public async Task InitializeAsync()
    {
        foreach (Setup setup in Enum.GetValues<Setup>())
        {
            _apps[setup] = await RunningApp.StartAsync(new TestAppSettings
            {
                Setup = setup,
                Options = o =>
                {
                    o.Masking.Level = MaskingLevel.Off;
                    o.Output.RepeatWindow = TimeSpan.Zero;
                },
            });
            await _apps[setup].GetAsync("/limited"); // Uses the only permit.
        }
    }

    public async Task DisposeAsync()
    {
        foreach (RunningApp app in _apps.Values)
        {
            await app.DisposeAsync();
        }
    }
}

/// <summary>Group 1 of the test plan: each rule in every setup, with one request that must match and one that must not.</summary>
public class RuleTests(SharedApps apps) : IClassFixture<SharedApps>
{
    public sealed record Case(string Rule, string Confidence, string Why, string Method, string Path, Action<HttpRequestMessage>? Configure = null, string Linked = "")
    {
        public override string ToString() => $"{Rule} {Method} {Path}";
    }

    private static readonly Case[] _cases =
    [
        new("K400.1", "Certain", "Parameter count expects int, but got 'abc'", "GET", "/count?count=abc"),
        new("K400.1", "Certain", "Parameter count expects int, but got 'abc'", "GET", "/optional?count=abc"),
        new("K400.1", "Certain", "Parameter id expects Guid, but got 'abc'", "GET", "/optional-guid?id=abc"),
        new("K400.1", "Certain", "Parameter day expects DayOfWeek, but got 'abc'", "GET", "/optional-day?day=abc"),
        new("K400.1", "Certain", "Parameter ids expects int[], but got 'abc'", "GET", "/ids?ids=abc"),
        new("K400.1", "Certain", "Parameter ids expects int[], but got 'abc'", "GET", "/optional-ids?ids=abc"),
        new("K400.2", "Certain", "Required parameter count was not sent in the query string", "GET", "/count"),
        new("K400.3", "Certain", "The JSON body is invalid at $.quantity", "POST", "/json", Json("""{"quantity":"many"}""")),
        new("K400.3", "Certain", "The JSON body is invalid at $.quantity", "POST", "/api/orders", Json("""{"quantity":"many"}""")),
        new("K400.3", "Certain", "The JSON body is invalid", "POST", "/api/orders", Json("{broken")),
        new("K400.4", "Certain", "No request body was sent for order", "POST", "/json"),
        new("K400.4", "Certain", "No request body was sent for order", "POST", "/api/orders", Json("")),
        new("K400.5", "Certain", "Validation failed for: Quantity", "POST", "/api/orders", Json("""{"quantity":99}""")),
        new("K400.5", "Certain", "Validation failed for: Quantity", "POST", "/plain/order", Form("Quantity=99")),
        new("K400.5", "Certain", "Validation failed for: Quantity", "POST", "/open", Form("Quantity=99")),
        new("K400.6", "Certain", "The antiforgery token is missing or invalid", "POST", "/form", Form("name=x")),
        new("K400.6", "Certain", "The antiforgery token is missing or invalid", "POST", "/plain/protected", Form("name=x")),
        new("K400.6", "Certain", "The antiforgery token is missing or invalid", "POST", "/contact", Form("Quantity=1")),
        new("K400.10", "Certain", "GET /status/{code:int} returned 400 itself", "GET", "/status/400"),
        new("K400.10", "Certain", "Kaaranam.TestApp.OrdersController.Reject returned 400 itself", "POST", "/api/orders/reject", Json("""{"quantity":1}""")),

        new("K401.1", "Certain", "No credentials were sent", "GET", "/secure"),
        new("K401.2", "Likely", "An Authorization header was sent, but scheme Test did not read it", "GET", "/secure", r => r.Header("Authorization", "Bearer abc")),
        new("K401.8", "Certain", "You are signed in with Test, but this endpoint accepts only Other", "GET", "/other", r => r.SignIn()),
        new("K401.10", "Certain", "GET /status/{code:int} returned 401 itself", "GET", "/status/401"),
        new("K401.11", "Certain", "Scheme Test rejected the credentials: Signature check failed for: reject", "GET", "/secure", r => r.SignIn("reject")),

        new("K403.1", "Certain", "This needs one of these roles: Manager, Owner", "GET", "/manager", r => r.SignIn()),
        new("K403.2", "Certain", "This needs claim department, with one of: Finance", "GET", "/claim", r => r.SignIn("department=Sales")),
        new("K403.3", "Likely", "The user has the role in claim roles, but the app reads roles from app-role", "GET", "/manager", r => r.SignIn("roles=Manager")),
        new("K403.4", "Certain", "Requirement MinimumAgeRequirement was not met", "GET", "/age", r => r.SignIn()),
        new("K403.4", "Certain", "Handler MinimumAgeHandler refused the request: The user is too young", "GET", "/age", r => r.SignIn("fail=reason")),
        new("K403.1", "Certain", "This needs one of these roles: Manager. Also not met: MinimumAgeRequirement", "GET", "/two", r => r.SignIn()),
        new("K403.5", "Likely", "This action accepts HTTPS only", "POST", "/api/orders/https"),
        new("K403.7", "Certain", "GET /status/{code:int} returned 403 itself", "GET", "/status/403"),
        new("K403.7", "Certain", "Kaaranam.TestApp.OrdersController.Forbidden returned 403 itself", "GET", "/api/orders/forbidden"),

        new("K404.1", "Certain", "No route matches GET /nothing/here/at/all", "GET", "/nothing/here/at/all"),
        new("K404.2", "Certain", "/products/abc fits /products/{id:int}, but abc does not meet int", "GET", "/products/abc"),
        new("K404.3", "Certain", "The route is correct. GET /products/{id:int} returned 404, so the item was probably not found", "GET", "/products/2"),
        new("K404.3", "Certain", "The route is correct. Kaaranam.TestApp.OrdersController.Get returned 404, so the item was probably not found", "GET", "/api/orders/2"),
        new("K404.4", "Likely", "No static file was found at /css/site.css", "GET", "/css/site.css"),

        new("K405.1", "Certain", "/count exists, but not for DELETE. Allowed: GET", "DELETE", "/count"),
        new("K406.1", "Certain", "The app cannot produce application/pdf", "GET", "/api/orders/pdf-only", r => r.Header("Accept", "application/pdf")),
        new("K415.1", "Certain", "Content-Type was text/plain; this endpoint accepts application/json", "POST", "/json", r => r.Content = new StringContent("x")),
        new("K415.1", "Certain", "Content-Type was application/json; this endpoint accepts application/xml", "POST", "/api/orders/xml-only", Json("{}")),

        new("KCORS.1", "Certain", "Origin https://bad.example is not in the CORS policy, so the browser blocks the response", "GET", "/", r => r.Header("Origin", "https://bad.example")),
        new("KCORS.2", "Certain", "The CORS policy does not allow PUT", "OPTIONS", "/", Preflight("PUT")),
        new("KCORS.2", "Certain", "The CORS policy does not allow x-new", "OPTIONS", "/", Preflight("GET", "x-known,x-new")),

        new("K503.1", "Certain", "The app's rate limit was reached. This is not an outage", "GET", "/limited"),
        new("K503.2", "Likely", "A health check reported Unhealthy", "GET", "/health"),
        new("KAPP.1", "Certain", "GET /status/{code:int} returned 418 itself", "GET", "/status/418"),
        new("KAPP.1", "Certain", "GET /status/{code:int} returned 503 itself", "GET", "/status/503"),

        new("K500.1", "Certain", "IMissingService is not registered; it is needed by NeedsMissingService", "GET", "/unregistered"),
        new("K500.1", "Certain", "IMissingService is not registered; it is needed by GET /unregistered-direct", "GET", "/unregistered-direct"),
        new("K500.2", "Certain", "Scoped service ScopedThing is used where only a singleton can live", "GET", "/scoped"),
        new("K500.3", "Certain", "The returned object refers back to itself", "GET", "/cycle"),
        new("K500.5", "Certain", "Two operations ran on the same DbContext together", "GET", "/dbcontext"),
        new("K500.6", "Likely", "The database call failed: SQLite Error 1: 'no such table: missing_table'.", "GET", "/database"),
        new("K500.9", "Certain", "More than one route matches: GET /same, GET /same", "GET", "/same"),
        new("K500.10", "Likely", "A null value was used in TestApplication.", "GET", "/null"),
        new("K500.10", "Likely", "A null value was used", "GET", "/wrapped"),
        new("K500.99", "Certain", "InvalidOperationException: The store is closed", "GET", "/throw"),
        new("K500.99", "Certain", "InvalidOperationException: The order store is closed", "GET", "/api/orders/throw"),
    ];

    public static TheoryData<int, Setup, string> Cases()
    {
        var data = new TheoryData<int, Setup, string>();
        for (int i = 0; i < _cases.Length; i++)
        {
            foreach (Setup setup in Enum.GetValues<Setup>())
            {
                data.Add(i, setup, _cases[i].ToString());
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Rule_matches_in_every_setup(int index, Setup setup, string name)
    {
        Case test = _cases[index];

        Reply reply = await apps[setup].SendAsync(new HttpMethod(test.Method), test.Path, test.Configure);

        Assert.True(test.Rule == reply.Rule, $"{name}: expected {test.Rule}, got {reply.Entry.Message} (escaped: {reply.Escaped?.Message})");
        Assert.Equal(test.Confidence, reply.Confidence);
        Assert.StartsWith(test.Why, reply.Why);
        Assert.Empty(apps[setup].Logs.Warnings);
        if (reply.Status is not null)
        {
            string linked = reply.Linked.Length > 0 ? ", " + reply.Linked.Replace(",", ", ") : "";
            Assert.Equal(setup is Setup.A or Setup.E ? test.Rule + linked : null, reply.Header);
        }
    }

    public static TheoryData<string, string, string> NearMisses() => new()
    {
        { "GET", "/count?count=5", "" },
        { "GET", "/products/1", "" },
        { "GET", "/status/204", "" },
        { "GET", "/status/302", "" },
        { "OPTIONS", "/", "https://good.example" },
        { "GET", "/", "https://good.example" },
        { "GET", "/", "http://localhost" }, // The app's own origin.
    };

    [Theory]
    [MemberData(nameof(NearMisses))]
    public async Task Correct_request_gives_no_output(string method, string path, string origin)
    {
        foreach (Setup setup in Enum.GetValues<Setup>())
        {
            Reply reply = await apps[setup].SendAsync(new HttpMethod(method), path, r =>
            {
                if (origin.Length > 0)
                {
                    r.Header("Origin", origin);
                }

                if (method == "OPTIONS")
                {
                    r.Header("Access-Control-Request-Method", "GET");
                    r.Header("Access-Control-Request-Headers", "x-known");
                }
            });

            Assert.Empty(reply.Explanations);
            Assert.Null(reply.Header);
        }
    }

    [Fact]
    public async Task Dotnet_10_exception_handler_links_the_client_error()
    {
        Reply reply = await apps[Setup.E].GetAsync("/count?count=abc");

        Assert.Equal("K400.1", reply.Rule);
        if (Environment.Version.Major == 10)
        {
            Assert.Equal(HttpStatusCode.InternalServerError, reply.Status);
            Assert.Equal("K500.11", reply.Linked);
        }
        else
        {
            Assert.Equal(HttpStatusCode.BadRequest, reply.Status);
            Assert.Equal("", reply.Linked);
        }
    }

    [Fact]
    public async Task Close_routes_are_suggested()
    {
        Reply reply = await apps[Setup.A].GetAsync("/custmers/5/orders");

        Assert.Equal("K404.1", reply.Rule);
        Assert.Contains("GET /customers/{id}/orders", reply.Fix);
    }

    [Fact]
    public async Task Allowed_origin_on_a_failing_endpoint_has_no_cors_link()
    {
        Reply reply = await apps[Setup.B].GetAsync("/status/400", r => r.Header("Origin", "https://good.example"));

        Assert.Equal("K400.10", reply.Rule);
        Assert.Equal("", reply.Linked);
    }

    [Fact]
    public async Task Blocked_origin_is_linked_to_an_error()
    {
        Reply reply = await apps[Setup.B].GetAsync("/status/400", r => r.Header("Origin", "https://bad.example"));

        Assert.Equal("K400.10", reply.Rule);
        Assert.Equal("KCORS.1", reply.Linked);
    }

    private static Action<HttpRequestMessage> Json(string json) => r => r.Content = RequestExtensions.Json(json);

    private static Action<HttpRequestMessage> Form(string form) =>
        r => r.Content = new StringContent(form, System.Text.Encoding.UTF8, "application/x-www-form-urlencoded");

    private static Action<HttpRequestMessage> Preflight(string method, string? headers = null) => r =>
    {
        r.Header("Origin", TestApplication.AllowedOrigin);
        r.Header("Access-Control-Request-Method", method);
        if (headers is not null)
        {
            r.Header("Access-Control-Request-Headers", headers);
        }
    };
}
