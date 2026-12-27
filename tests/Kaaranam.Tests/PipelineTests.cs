using System.Net;
using Kaaranam.TestApp;
using Kaaranam.Tests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Kaaranam.Tests;

/// <summary>Rules and look-alikes that need a different order of middleware.</summary>
public class PipelineTests
{
    private static Task<RunningApp> StartAsync(
        Setup setup = Setup.A, Action<WebApplication>? pipeline = null, Action<WebApplicationBuilder>? services = null,
        Action<WebApplication>? endpoints = null, Action<WebApplication>? before = null,
        Dictionary<string, string?>? configuration = null, bool problemDetails = false) =>
        RunningApp.StartAsync(new TestAppSettings
        {
            Setup = setup,
            Pipeline = pipeline,
            Services = services,
            Endpoints = endpoints,
            Before = before,
            ProblemDetails = problemDetails,
            Configuration = configuration ?? [],
            Options = o =>
            {
                o.Masking.Level = MaskingLevel.Off;
                o.Output.RepeatWindow = TimeSpan.Zero;
            },
        });

    [Theory]
    [InlineData(Setup.A)]
    [InlineData(Setup.B)]
    [InlineData(Setup.C)]
    public async Task K401_9_authorization_before_authentication(Setup setup)
    {
        await using RunningApp app = await StartAsync(setup, a =>
        {
            a.UseRouting();
            a.UseAuthorization();
            a.UseAuthentication();
            a.UseAntiforgery();
        });

        Reply reply = await app.GetAsync("/secure", r => r.SignIn());

        Assert.Equal("K401.9", reply.Rule);
        Assert.Equal("Likely", reply.Confidence);
    }

    [Fact]
    public async Task Preflight_without_cors_is_K405_2_and_delete_is_K405_1()
    {
        await using RunningApp app = await StartAsync(pipeline: a =>
        {
            a.UseRouting();
            a.UseAuthorization();
            a.UseAntiforgery();
        });

        Reply preflight = await app.SendAsync(HttpMethod.Options, "/count", r =>
        {
            r.Header("Origin", "https://site.example");
            r.Header("Access-Control-Request-Method", "GET");
        });
        Reply delete = await app.SendAsync(HttpMethod.Delete, "/count");

        Assert.Equal("K405.2", preflight.Rule);
        Assert.Equal("K405.1", delete.Rule);
    }

    [Fact]
    public async Task KCORS_3_is_linked_to_a_401_that_was_sent_before_cors()
    {
        await using RunningApp app = await StartAsync(pipeline: a =>
        {
            a.UseRouting();
            a.UseAuthentication();
            a.UseAuthorization();
            a.UseAntiforgery();
        });

        Reply cross = await app.GetAsync("/secure", r => r.Header("Origin", "https://site.example"));
        Reply same = await app.GetAsync("/secure", r => r.Header("Origin", "http://localhost"));

        Assert.Equal("K401.1", cross.Rule);
        Assert.Equal("KCORS.3", cross.Linked);
        Assert.Equal("K401.1", same.Rule);
        Assert.Equal("", same.Linked);
    }

    [Fact]
    public async Task KCORS_4_when_no_policy_is_found()
    {
        await using RunningApp app = await StartAsync(pipeline: a =>
        {
            a.UseRouting();
            a.UseCors("no-such-policy");
            a.UseAuthorization();
            a.UseAntiforgery();
        });

        Reply reply = await app.GetAsync("/", r => r.Header("Origin", "https://site.example"));

        Assert.Equal(HttpStatusCode.OK, reply.Status);
        Assert.Equal("KCORS.4", reply.Rule);
    }

    [Theory]
    [InlineData("auth", "/secure", "UseAuthorization()")]
    [InlineData("cors", "/cors-endpoint", "UseCors()")]
    [InlineData("antiforgery", "/form", "UseAntiforgery()")]
    public async Task K500_7_missing_middleware(string missing, string path, string expected)
    {
        await using RunningApp app = await RunningApp.StartAsync(new TestAppSettings
        {
            Setup = Setup.B,
            Options = o => o.Masking.Level = MaskingLevel.Off,
            Before = _ => { },
            Pipeline = a =>
            {
                // WebApplication adds authorization by itself. A hand-made pipeline, as in Startup classes, does not.
                ((IApplicationBuilder)a).Properties["__AuthorizationMiddlewareSet"] = true;
                ((IApplicationBuilder)a).Properties["__AuthenticationMiddlewareSet"] = true;
                ((IApplicationBuilder)a).Properties["__AntiforgeryMiddlewareSet"] = true;
                a.UseRouting();
                if (missing != "cors")
                {
                    a.UseCors();
                }

                if (missing != "auth")
                {
                    a.UseAuthorization();
                }

                if (missing != "antiforgery")
                {
                    a.UseAntiforgery();
                }
            },
            Endpoints = a => a.MapGet("/cors-endpoint", () => 1).RequireCors("open"),
        });

        HttpMethod method = path == "/form" ? HttpMethod.Post : HttpMethod.Get;
        Reply reply = await app.SendAsync(method, path, r =>
        {
            if (path == "/form")
            {
                r.Content = new FormUrlEncodedContent([new("name", "x")]);
            }
        });

        if (missing == "antiforgery" && Environment.Version.Major >= 11)
        {
            // .NET 11 adds its cross-site protection by itself, which satisfies the endpoint.
            Assert.Empty(reply.Explanations);
            return;
        }

        Assert.Equal("K500.7", reply.Rule);
        Assert.Contains(expected, reply.Why);
    }

    [Fact]
    public async Task K500_8_no_default_scheme()
    {
        await using RunningApp app = await StartAsync(Setup.B, services: b =>
            b.Services.Configure<Microsoft.AspNetCore.Authentication.AuthenticationOptions>(o =>
            {
                o.DefaultScheme = null;
#pragma warning disable CS0618
                AppContext.SetSwitch("Microsoft.AspNetCore.Authentication.SuppressAutoDefaultScheme", true);
#pragma warning restore CS0618
            }));

        Reply reply = await app.GetAsync("/secure");

        Assert.Equal("K500.8", reply.Rule);
    }

    [Fact]
    public async Task K400_8_host_filtering()
    {
        await using RunningApp app = await StartAsync(Setup.B, configuration: new() { ["AllowedHosts"] = "shop.example" });

        Reply reply = await app.GetAsync("/", r => r.Headers.Host = "evil.example");

        Assert.Equal(HttpStatusCode.BadRequest, reply.Status);
        Assert.Equal("K400.8", reply.Rule);
        Assert.Equal("Host evil.example is not in AllowedHosts", reply.Why);
    }

    [Fact]
    public async Task K400_7_cross_site_post_on_dotnet_11()
    {
        await using RunningApp app = await StartAsync(pipeline: a =>
        {
            a.UseRouting();
            a.UseAuthorization();
        });

        Reply reply = await app.PostAsync("/form", new FormUrlEncodedContent([new("name", "x")]), r =>
        {
            r.Header("Origin", "https://other.example");
            r.Header("Sec-Fetch-Site", "cross-site");
        });

        // .NET 10 has no such protection. The endpoint then needs UseAntiforgery(), which this pipeline lacks.
        Assert.Equal(Environment.Version.Major == 10 ? "K500.7" : "K400.7", reply.Rule);
    }

    [Theory]
    [InlineData(true, "K400.5", "Certain")]
    [InlineData(false, "K400.10", "Likely")]
    public async Task Minimal_api_validation(bool problemDetails, string rule, string confidence)
    {
        await using RunningApp app = await StartAsync(Setup.B, problemDetails: problemDetails);

        Reply reply = await app.PostAsync("/validated", RequestExtensions.Json("""{"quantity":99}"""));

        Assert.Equal(HttpStatusCode.BadRequest, reply.Status);
        Assert.Equal(rule, reply.Rule);
        Assert.Equal(confidence, reply.Confidence);
    }

    [Fact]
    public async Task Status_code_pages_with_reexecute_keep_the_original_cause()
    {
        await using RunningApp app = await StartAsync(
            Setup.B,
            before: a => a.UseStatusCodePagesWithReExecute("/error/{0}"),
            endpoints: a => a.MapGet("/error/{code}", (int code) => "page for " + code));

        Reply unknown = await app.GetAsync("/unknown/path/here");
        Reply missing = await app.GetAsync("/products/2");

        Assert.Equal("page for 404", unknown.Body);
        Assert.Equal("K404.1", unknown.Rule);
        Assert.Equal("page for 404", missing.Body);
        Assert.Equal("K404.3", missing.Rule);
    }

    [Fact]
    public async Task Middleware_that_answers_for_a_matched_endpoint_is_not_blamed_on_the_endpoint()
    {
        await using RunningApp app = await StartAsync(Setup.B, pipeline: a =>
        {
            a.UseRouting();
            a.Use((HttpContext context, RequestDelegate next) =>
            {
                context.Response.StatusCode = 403;
                return Task.CompletedTask;
            });
        });

        Reply reply = await app.GetAsync("/count?count=1");

        Assert.Equal("KNONE", reply.Rule);
        Assert.Contains("endpoint ran: no", reply.Entry.Message);
    }

    [Fact]
    public async Task Fallback_route_for_non_files_does_not_look_like_a_constraint_error()
    {
        await using RunningApp app = await StartAsync(Setup.B, endpoints: a => a.MapFallback(() => "app shell"));

        Reply reply = await app.GetAsync("/js/app.js");

        Assert.Equal("K404.4", reply.Rule);
    }

    [Fact]
    public async Task Source_generated_endpoints_report_the_same_events()
    {
        // This lambda is compiled with the Minimal API source generator, unlike those in the test app.
        await using RunningApp app = await StartAsync(Setup.B, endpoints: a =>
        {
            a.MapGet("/generated", (int number) => number);
        });

        Assert.Equal("K400.1", (await app.GetAsync("/generated?number=x")).Rule);
        Assert.Equal("K400.2", (await app.GetAsync("/generated")).Rule);
    }

    [Theory]
    [InlineData(Setup.A)]
    [InlineData(Setup.B)]
    public async Task Rate_limit_with_status_429_is_still_K503_1(Setup setup)
    {
        await using RunningApp app = await StartAsync(setup, services: b =>
            b.Services.Configure<Microsoft.AspNetCore.RateLimiting.RateLimiterOptions>(o => o.RejectionStatusCode = 429));

        await app.GetAsync("/limited");
        Reply reply = await app.GetAsync("/limited");

        Assert.Equal(HttpStatusCode.TooManyRequests, reply.Status);
        Assert.Equal("K503.1", reply.Rule);
        Assert.DoesNotContain("RejectionStatusCode", reply.Fix);
    }

    [Fact]
    public async Task Cookie_login_redirect_gives_no_output()
    {
        await using RunningApp app = await StartAsync(Setup.B, services: b =>
            b.Services.AddAuthentication("Cookies").AddCookie("Cookies"));

        Reply reply = await app.GetAsync("/secure");

        Assert.Empty(reply.Explanations);
    }
}
