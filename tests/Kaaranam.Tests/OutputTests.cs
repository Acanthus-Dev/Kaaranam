using System.Net;
using System.Text.Json;
using Kaaranam.TestApp;
using Kaaranam.Tests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Kaaranam.Tests;

/// <summary>The log, the header and every row of the situation table in docs/OUTPUT-AND-MASKING.md.</summary>
public class OutputTests
{
    private static Task<RunningApp> StartAsync(
        Setup setup = Setup.A, MaskingLevel? level = null, bool problemDetails = false,
        Action<WebApplicationBuilder>? services = null, Action<WebApplication>? endpoints = null,
        Action<WebApplication>? before = null, bool kestrel = false, Action<KaaranamOptions>? options = null) =>
        RunningApp.StartAsync(
            new TestAppSettings
            {
                Setup = setup,
                ProblemDetails = problemDetails,
                Services = services,
                Endpoints = endpoints,
                Before = before,
                Options = o =>
                {
                    o.Output.ResponseHeader = true;
                    o.Output.ResponseBody = true;
                    if (level is { } value)
                    {
                        o.Masking.Level = value;
                    }

                    options?.Invoke(o);
                },
            },
            kestrel);

    private static JsonElement Field(Reply reply) => JsonDocument.Parse(reply.Body).RootElement.GetProperty("kaaranam");

    [Fact]
    public async Task Empty_error_response_gets_new_problem_details()
    {
        await using RunningApp app = await StartAsync();

        Reply reply = await app.GetAsync("/manager", r => r.SignIn());

        JsonElement root = JsonDocument.Parse(reply.Body).RootElement;
        Assert.Equal("application/problem+json", reply.Headers["Content-Type"]);
        Assert.Equal("https://tools.ietf.org/html/rfc9110#section-15.5.4", root.GetProperty("type").GetString());
        Assert.Equal("Forbidden", root.GetProperty("title").GetString());
        Assert.Equal(403, root.GetProperty("status").GetInt32());
        JsonElement field = root.GetProperty("kaaranam");
        Assert.Equal("K403.1", field.GetProperty("rule").GetString());
        Assert.Equal("certain", field.GetProperty("confidence").GetString());
        Assert.Equal("This needs one of these roles: Manager, Owner", field.GetProperty("why").GetString());
        Assert.Equal("Give the user a role, or change the policy", field.GetProperty("fix").GetString());
        Assert.Equal(0, field.GetProperty("linked").GetArrayLength());
        Assert.Equal("K403.1", reply.Header);
        Assert.Equal("K403.1", reply.Rule);
    }

    [Theory]
    [InlineData("/api/orders/2", 404, "K404.3")] // Created by [ApiController].
    [InlineData("/api/orders/problem", 409, "KAPP.1")] // Problem() in a controller.
    public async Task Mvc_problem_details_get_an_extra_field(string path, int status, string rule)
    {
        await using RunningApp app = await StartAsync(Setup.B, MaskingLevel.Standard);

        Reply reply = await app.GetAsync(path);

        Assert.Equal(status, (int)reply.Status!);
        Assert.Equal(status, JsonDocument.Parse(reply.Body).RootElement.GetProperty("status").GetInt32());
        Assert.Equal(rule, Field(reply).GetProperty("rule").GetString());
        Assert.Equal(rule, reply.Rule);
    }

    [Fact]
    public async Task Mvc_validation_problem_gets_an_extra_field()
    {
        await using RunningApp app = await StartAsync(Setup.B, MaskingLevel.Standard);

        Reply reply = await app.PostAsync("/api/orders", RequestExtensions.Json("""{"quantity":99,"password":"abc"}"""));

        Assert.True(JsonDocument.Parse(reply.Body).RootElement.TryGetProperty("errors", out _));
        Assert.Equal("K400.5", Field(reply).GetProperty("rule").GetString());
        Assert.Contains("Quantity", Field(reply).GetProperty("why").GetString());
    }

    [Theory]
    [InlineData("/problem/409", "KAPP.1")] // Results.Problem in a Minimal API.
    [InlineData("/throw", "K500.99")] // The exception handler.
    [InlineData("/count?count=x", "K400.1")]
    public async Task Problem_details_from_the_service_get_an_extra_field(string path, string rule)
    {
        foreach (Setup setup in new[] { Setup.C, Setup.E })
        {
            await using RunningApp app = await StartAsync(setup, MaskingLevel.Standard);

            Reply reply = await app.GetAsync(path);

            Assert.Equal(rule, Field(reply).GetProperty("rule").GetString());
            Assert.StartsWith(rule, reply.Header);
            Assert.Equal(rule, reply.Rule);
        }
    }

    [Fact]
    public async Task Developer_page_as_problem_details_gets_an_extra_field()
    {
        await using RunningApp app = await StartAsync(Setup.A, problemDetails: true);

        Reply reply = await app.GetAsync("/throw");

        Assert.Equal("K500.99", Field(reply).GetProperty("rule").GetString());
        Assert.Equal("K500.99", reply.Header);
    }

    [Fact]
    public async Task Results_Problem_without_the_service_is_left_alone()
    {
        await using RunningApp app = await StartAsync(Setup.B, problemDetails: false);

        Reply reply = await app.GetAsync("/problem/409");

        Assert.DoesNotContain("kaaranam", reply.Body);
        Assert.Equal("KAPP.1", reply.Header);
    }

    [Fact]
    public async Task The_app_s_own_callback_still_runs()
    {
        await using RunningApp app = await StartAsync(Setup.C, services: b =>
            b.Services.AddProblemDetails(o => o.CustomizeProblemDetails = c => c.ProblemDetails.Extensions["app"] = "own"));

        Reply reply = await app.GetAsync("/problem/409");

        Assert.Equal("own", JsonDocument.Parse(reply.Body).RootElement.GetProperty("app").GetString());
        Assert.Equal("KAPP.1", Field(reply).GetProperty("rule").GetString());
    }

    [Fact]
    public async Task Problem_details_object_that_the_app_reuses_is_not_changed()
    {
        await using RunningApp app = await StartAsync(Setup.B, services: b =>
        {
            b.Services.AddSingleton<SharedProblem>();
            b.Services.AddControllers().AddApplicationPart(typeof(SharedProblemController).Assembly);
        });

        Reply first = await app.GetAsync("/shared-problem");

        Assert.Equal("KAPP.1", Field(first).GetProperty("rule").GetString());
        Assert.Empty(app.App.Services.GetRequiredService<SharedProblem>().Problem.Extensions);
    }

    [Fact]
    public async Task Any_other_body_is_not_touched()
    {
        await using RunningApp app = await StartAsync();

        Reply reply = await app.GetAsync("/text/409");

        Assert.Equal("app text", reply.Body);
        Assert.Equal("KAPP.1", reply.Header);
        Assert.Equal("KAPP.1", reply.Rule);
    }

    [Fact]
    public async Task Exception_without_handler_is_logged_only()
    {
        await using RunningApp app = await StartAsync(Setup.B, kestrel: true);

        Reply reply = await app.GetAsync("/throw");

        Assert.Equal(HttpStatusCode.InternalServerError, reply.Status);
        Assert.Equal("", reply.Body);
        Assert.Null(reply.Header);
        Assert.Equal("K500.99", reply.Rule);
    }

    [Fact]
    public async Task Head_gets_a_header_but_no_body()
    {
        await using RunningApp app = await StartAsync(kestrel: true);

        Reply reply = await app.SendAsync(HttpMethod.Head, "/missing");

        Assert.Equal("K404.1", reply.Header);
        Assert.False(reply.Headers.ContainsKey("Content-Type"));
    }

    [Fact]
    public async Task Preflight_204_gets_a_header_but_no_body()
    {
        await using RunningApp app = await StartAsync(kestrel: true);

        Reply reply = await app.SendAsync(HttpMethod.Options, "/", r =>
        {
            r.Header("Origin", "https://bad.example");
            r.Header("Access-Control-Request-Method", "GET");
        });

        Assert.Equal(HttpStatusCode.NoContent, reply.Status);
        Assert.Equal("KCORS.1", reply.Header);
        Assert.Equal("", reply.Body);
    }

    [Fact]
    public async Task Browser_navigation_keeps_an_empty_body()
    {
        await using RunningApp app = await StartAsync();

        Reply reply = await app.GetAsync("/missing", r => r.Header("Accept", "text/html,application/xhtml+xml"));

        Assert.Equal("", reply.Body);
        Assert.Equal("K404.1", reply.Header);
    }

    [Fact]
    public async Task Explicit_content_length_is_respected()
    {
        await using RunningApp app = await StartAsync(endpoints: a => a.MapGet("/empty-409", (HttpContext context) =>
        {
            context.Response.StatusCode = 409;
            context.Response.ContentLength = 0;
        }));

        Reply reply = await app.GetAsync("/empty-409");

        Assert.Equal("", reply.Body);
        Assert.Equal("KAPP.1", reply.Header);
    }

    [Fact]
    public async Task Unexplained_response_has_no_header_and_no_body()
    {
        await using RunningApp app = await StartAsync(before: a => a.Use((HttpContext context, RequestDelegate next) =>
        {
            context.Response.StatusCode = 418;
            return Task.CompletedTask;
        }));

        Reply reply = await app.GetAsync("/");

        Assert.Null(reply.Header);
        Assert.Equal("", reply.Body);
        Assert.Equal("KNONE", reply.Rule);
        Assert.Contains("No explanation available", reply.Entry.Message);
        Assert.Contains("Evidence: stopped at: App", reply.Entry.Message);
    }

    [Fact]
    public async Task Close_routes_for_the_same_method_come_first()
    {
        await using RunningApp app = await StartAsync(endpoints: a =>
        {
            a.MapPost("/parcels", () => "");
            a.MapPut("/parcels", () => "");
            a.MapDelete("/parcels", () => "");
            a.MapGet("/parcels", () => "");
        });

        Reply reply = await app.GetAsync("/parcls");

        Assert.Equal("K404.1", reply.Rule);
        Assert.Equal("Did you mean: GET /parcels, POST /parcels, PUT /parcels", reply.Fix);
    }

    [Fact]
    public async Task A_closer_route_wins_over_one_with_the_same_method()
    {
        await using RunningApp app = await StartAsync(endpoints: a =>
        {
            a.MapGet("/parcel-box", () => "");
            a.MapPost("/parcel-bag", () => "");
        });

        Reply reply = await app.GetAsync("/parcel-bags");

        Assert.Equal("Did you mean: POST /parcel-bag, GET /parcel-box", reply.Fix);
    }

    [Fact]
    public async Task Close_routes_for_other_methods_only_say_so()
    {
        await using RunningApp app = await StartAsync(endpoints: a =>
        {
            a.MapPost("/parcels", () => "");
            a.MapGet("/parcels/{id:int}", (int id) => id);
        });

        Reply reply = await app.GetAsync("/parcls");

        Assert.Equal("No close route accepts GET. Did you mean: POST /parcels", reply.Fix);
    }

    [Theory]
    [InlineData("text/plain", "Content-Type was text/plain; this endpoint accepts application/json")]
    [InlineData("TEXT/Plain; charset=utf-8", "Content-Type was text/plain; this endpoint accepts application/json")]
    [InlineData("multipart/form-data; boundary=private-text", "Content-Type was multipart/form-data; this endpoint accepts application/json")]
    [InlineData("application/x-customer-asha", "Content-Type was ap***; this endpoint accepts application/json")]
    [InlineData("not a media type", "Content-Type was no***; this endpoint accepts application/json")]
    public async Task Well_known_content_type_is_shown_at_standard(string sent, string why)
    {
        await using RunningApp standard = await StartAsync(level: MaskingLevel.Standard);
        await using RunningApp strict = await StartAsync(level: MaskingLevel.Strict);

        Reply shown = await standard.PostAsync("/json", Body());
        Reply hidden = await strict.PostAsync("/json", Body());

        Assert.Equal("K415.1", shown.Rule);
        Assert.Equal(why, shown.Why);
        Assert.Equal("The request's Content-Type is not supported; this endpoint accepts application/json", hidden.Why);

        ByteArrayContent Body()
        {
            var content = new ByteArrayContent([1]);
            content.Headers.TryAddWithoutValidation("Content-Type", sent);
            return content;
        }
    }

    [Theory]
    [InlineData(MaskingLevel.Off)]
    [InlineData(MaskingLevel.Standard)]
    [InlineData(MaskingLevel.Strict)]
    public async Task Secret_in_a_content_type_is_hidden(MaskingLevel level)
    {
        await using RunningApp app = await StartAsync(level: level);
        var content = new ByteArrayContent([1]);
        content.Headers.TryAddWithoutValidation("Content-Type", "text/plain; password=hunter2secret");

        Reply reply = await app.PostAsync("/json", content);

        Assert.Equal("K415.1", reply.Rule);
        Assert.DoesNotContain("hunter2", reply.Entry.Message + reply.Body);
    }

    [Fact]
    public async Task Close_routes_are_not_in_a_strict_body()
    {
        await using RunningApp strict = await StartAsync(level: MaskingLevel.Strict);
        await using RunningApp standard = await StartAsync(level: MaskingLevel.Standard);

        Reply hidden = await strict.GetAsync("/custmers/5/orders");
        Reply shown = await standard.GetAsync("/custmers/5/orders");

        Assert.DoesNotContain("customers", hidden.Body);
        Assert.DoesNotContain("custmers", hidden.Body);
        Assert.Contains("customers", hidden.Fix);
        Assert.Contains("customers", shown.Body);
    }

    [Fact]
    public async Task Development_log_has_several_lines_and_a_sample()
    {
        await using RunningApp app = await RunningApp.StartAsync();

        Reply reply = await app.GetAsync("/manager", r =>
        {
            r.SignIn();
            r.Header("Origin", "https://bad.example");
        });

        Assert.Equal(
            """
            403 GET /manager   K403.1   Certain
            Why:  This needs one of these roles: Manager, Owner
            Fix:  Give the user a role, or change the policy
                  builder.Services.AddAuthorization(o =>
                      o.AddPolicy("<policy>", p => p.RequireRole("<role>")));
            Also: KCORS.1  Origin https://bad.example is not in the CORS policy, so the browser blocks the response
            """.ReplaceLineEndings("\n"),
            reply.Entry.Message);
        Assert.Equal(LogLevel.Information, reply.Entry.Level);
    }

    [Fact]
    public async Task Production_log_is_one_structured_line()
    {
        await using RunningApp app = await RunningApp.StartAsync(new TestAppSettings { Setup = Setup.B });

        Reply reply = await app.GetAsync("/manager", r => r.SignIn());

        Assert.DoesNotContain('\n', reply.Entry.Message);
        Assert.StartsWith(
            "403 GET /manager K403.1 Certain. Why: This needs a role that the user does not have. Fix: Give the user a role, or change the policy.",
            reply.Entry.Message);
        foreach (string name in new[] { "RuleId", "Confidence", "StatusCode", "Method", "Route", "Why", "Fix", "LinkedRules", "TraceId" })
        {
            Assert.True(reply.Entry.Values.ContainsKey(name), name);
        }

        Assert.Equal(403, reply.Entry.Values["StatusCode"]);
        Assert.False(reply.Entry.Values.ContainsKey("CodeSample"));
    }

    [Fact]
    public async Task Server_errors_are_warnings()
    {
        await using RunningApp app = await RunningApp.StartAsync(new TestAppSettings { Setup = Setup.C });

        Assert.Equal(LogLevel.Warning, (await app.GetAsync("/throw")).Entry.Level);
    }

    [Fact]
    public async Task A_thousand_identical_404s_in_production_give_one_line_and_then_a_count()
    {
        await using RunningApp app = await StartAsync(Setup.B, options: o => o.Output.RepeatWindow = TimeSpan.FromSeconds(30));
        for (int i = 0; i < 1000; i++)
        {
            await app.Client.GetAsync("/wp-admin/" + (i % 7));
        }

        Assert.Single(app.Logs.Explanations);
    }

    [Theory]
    [InlineData("KAPP.1", "/status/409", "/status/422")]
    [InlineData("K500.99", "/fail/state", "/fail/format")]
    [InlineData("KNONE", "/none/412", "/none/416")]
    public async Task Different_problems_of_one_rule_and_route_do_not_hide_each_other(string rule, string first, string second)
    {
        await using RunningApp app = await StartAsync(
            Setup.C, options: o => o.Output.RepeatWindow = TimeSpan.FromSeconds(30),
            before: a => a.Use((HttpContext context, RequestDelegate next) =>
            {
                if (context.Request.Path.StartsWithSegments("/none", out PathString status))
                {
                    context.Response.StatusCode = int.Parse(status.Value![1..]);
                    return Task.CompletedTask;
                }

                return next(context);
            }),
            endpoints: a => a.MapGet("/fail/{kind}", string (string kind) =>
                throw (kind == "state" ? new InvalidOperationException("one") : new FormatException("two"))));

        Assert.Equal(rule, (await app.GetAsync(first)).Rule);
        Assert.Equal(rule, (await app.GetAsync(second)).Rule);
        Assert.Empty((await app.GetAsync(first)).Explanations);
        Assert.Empty((await app.GetAsync(second)).Explanations);
    }

    [Fact]
    public async Task A_new_linked_cause_is_not_hidden()
    {
        await using RunningApp app = await StartAsync(Setup.C, options: o => o.Output.RepeatWindow = TimeSpan.FromSeconds(30));

        Assert.Equal("", (await app.GetAsync("/status/409")).Linked);
        Assert.Equal("KCORS.1", (await app.GetAsync("/status/409", r => r.Header("Origin", "https://bad.example"))).Linked);
        Assert.Empty((await app.GetAsync("/status/409", r => r.Header("Origin", "https://worse.example"))).Explanations);
    }

    [Fact]
    public async Task Skipped_entries_are_counted()
    {
        await using RunningApp app = await StartAsync(Setup.B, options: o => o.Output.RepeatWindow = TimeSpan.FromSeconds(1));
        for (int i = 0; i < 3; i++)
        {
            await app.Client.GetAsync("/wp-admin");
        }

        await Task.Delay(1100);
        Reply reply = await app.GetAsync("/wp-admin");

        Assert.Equal(2, reply.Entry.Values["Skipped"]);
        Assert.Contains("Skipped 2 similar", reply.Entry.Message);
    }
}

public sealed class SharedProblem
{
    public ProblemDetails Problem { get; } = new() { Status = 409, Title = "Shared" };
}

[ApiController]
public sealed class SharedProblemController(SharedProblem shared) : ControllerBase
{
    [HttpGet("/shared-problem")]
    public IActionResult Get() => Conflict(shared.Problem);
}
