using System.Net;
using Kaaranam.TestApp;
using Kaaranam.Tests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Kaaranam.Tests;

/// <summary>Group 6 of the test plan, and custom rules.</summary>
public class RobustnessTests
{
    public sealed class LicenceExpiredException : Exception;

    private sealed class LicenceRule : IResponseRule
    {
        public string Id => "ACME402.1";

        public Explanation? Explain(ResponseEvidence evidence) =>
            evidence.StatusCode == 402 && evidence.EndpointRan
                ? Explanation.Certain(why: "The customer's licence has expired", fix: "Renew it in the admin portal")
                : null;
    }

    private sealed class ThrowingRule : IResponseRule
    {
        public string Id => "ACME.2";

        public Explanation? Explain(ResponseEvidence evidence) => throw new InvalidOperationException("secret detail");
    }

    private sealed class ReservedRule : IResponseRule
    {
        public string Id => "K402.1";

        public Explanation? Explain(ResponseEvidence evidence) => Explanation.Certain("no", "no");
    }

    private interface IUnknown;

    private sealed class RuleThatCannotBeCreated(IUnknown unknown) : IResponseRule
    {
        public string Id => unknown.ToString()!;

        public Explanation? Explain(ResponseEvidence evidence) => null;
    }

    private static Task<RunningApp> StartAsync(
        Action<WebApplicationBuilder>? services = null, Action<WebApplication>? endpoints = null, Setup setup = Setup.A,
        Action<WebApplication>? before = null) =>
        RunningApp.StartAsync(new TestAppSettings { Setup = setup, Services = services, Endpoints = endpoints, Before = before });

    [Fact]
    public async Task Custom_rule_explains_the_app_s_own_status()
    {
        await using RunningApp app = await StartAsync(b => b.Services.AddKaaranamRule<LicenceRule>().AddKaaranamRule<LicenceRule>());

        Reply reply = await app.GetAsync("/status/402");

        Assert.Equal("ACME402.1", reply.Rule);
        Assert.Equal("The customer's licence has expired", reply.Why);
        Assert.Equal("ACME402.1", reply.Header);
    }

    [Fact]
    public async Task Throwing_rule_changes_nothing_and_is_reported_once()
    {
        await using RunningApp app = await StartAsync(b => b.Services.AddKaaranamRule<ThrowingRule>());

        Reply reply = await app.GetAsync("/status/402");
        await app.GetAsync("/status/402");

        Assert.Equal(HttpStatusCode.PaymentRequired, reply.Status);
        Assert.Equal("KAPP.1", reply.Rule);
        Assert.DoesNotContain("secret detail", Assert.Single(app.Logs.Warnings).Message);
    }

    [Fact]
    public async Task Reserved_id_is_refused_with_a_warning()
    {
        await using RunningApp app = await StartAsync(b => b.Services.AddKaaranamRule<ReservedRule>());

        Assert.Contains("K402.1", Assert.Single(app.Logs.Warnings).Message);
        Assert.Equal("KAPP.1", (await app.GetAsync("/status/402")).Rule);
    }

    [Fact]
    public async Task Rule_that_cannot_be_created_does_not_stop_the_app()
    {
        await using RunningApp app = await StartAsync(b => b.Services.AddKaaranamRule<RuleThatCannotBeCreated>());

        Assert.Equal("KAPP.1", (await app.GetAsync("/status/402")).Rule);
        Assert.Contains("custom rules", Assert.Single(app.Logs.Warnings).Message);
    }

    private sealed class BrokenLogs : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new Broken(categoryName);

        public void Dispose()
        {
        }

        private sealed class Broken(string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (category == "Kaaranam")
                {
                    throw new IOException("The log disk is full");
                }
            }
        }
    }

    [Fact]
    public async Task Log_output_that_throws_does_not_break_the_response()
    {
        await using RunningApp app = await StartAsync(b => b.Logging.AddProvider(new BrokenLogs()));

        Reply reply = await app.GetAsync("/status/402");

        Assert.Null(reply.Escaped);
        Assert.Equal(HttpStatusCode.PaymentRequired, reply.Status);
    }

    [Fact]
    public async Task Collector_that_throws_does_not_break_the_request()
    {
        await using RunningApp app = await StartAsync(b => b.Services
            .AddSingleton<Microsoft.AspNetCore.Authentication.IAuthenticationSchemeProvider, FlakySchemes>());

        Reply reply = await app.GetAsync("/secure");

        Assert.Equal(HttpStatusCode.Unauthorized, reply.Status);
        Assert.Contains("authentication", Assert.Single(app.Logs.Warnings).Message);
    }

    /// <summary>Works for the framework, but not when called from Kaaranam's collector.</summary>
    private sealed class FlakySchemes(Microsoft.Extensions.Options.IOptions<Microsoft.AspNetCore.Authentication.AuthenticationOptions> options)
        : Microsoft.AspNetCore.Authentication.AuthenticationSchemeProvider(options)
    {
        public override Task<Microsoft.AspNetCore.Authentication.AuthenticationScheme?> GetDefaultAuthenticateSchemeAsync() =>
            new System.Diagnostics.StackTrace().ToString().Contains("Kaaranam.Collectors")
                ? throw new InvalidOperationException()
                : base.GetDefaultAuthenticateSchemeAsync();
    }

    [Fact]
    public async Task Exception_reaches_the_server_unchanged()
    {
        var thrown = new LicenceExpiredException();
        await using RunningApp app = await StartAsync(
            endpoints: a => a.MapGet("/mine", string () => throw thrown), setup: Setup.B);

        Reply reply = await app.GetAsync("/mine");

        Assert.Same(thrown, reply.Escaped);
        Assert.Equal("K500.99", reply.Rule);
    }

    [Fact]
    public async Task Evidence_is_dropped_when_the_request_ends()
    {
        Hosting.RequestState? state = null;
        await using RunningApp app = await StartAsync(before: a => a.Use((HttpContext context, RequestDelegate next) =>
        {
            state = context.Features.Get<Hosting.RequestState>();
            return next(context);
        }));

        await app.GetAsync("/secure");
        Assert.False(state!.HasEvidence);

        // Work that outlives the request must not bring it back.
        state.Record("late", evidence => evidence.SetRateLimited());
        Assert.False(state.HasEvidence);
        Assert.Null(state.Explain(500));
        Assert.Null(Hosting.RequestState.Current);
    }

    [Fact]
    public async Task Parallel_requests_do_not_mix_their_evidence()
    {
        await using RunningApp app = await StartAsync();
        (string Path, string Rule)[] kinds =
        [
            ("/secure", "K401.1"), ("/missing", "K404.1"), ("/products/abc", "K404.2"), ("/products/2", "K404.3"),
            ("/count?count=x", "K400.1"), ("/count", "K400.2"), ("/status/403", "K403.7"), ("/throw", "K500.99"),
            ("/unregistered", "K500.1"), ("/", ""),
        ];

        await Parallel.ForEachAsync(Enumerable.Range(0, 200), new ParallelOptions { MaxDegreeOfParallelism = 32 }, async (i, token) =>
        {
            (string path, string rule) = kinds[i % kinds.Length];
            using HttpResponseMessage response = await app.Client.GetAsync(path, token);
            string header = response.Headers.TryGetValues("X-Kaaranam", out var values) ? values.Single() : "";
            Assert.Equal(rule, header);
        });

        Assert.Equal(180, app.Logs.Explanations.Count);
    }

    [Fact]
    public async Task Parallel_work_inside_a_request_is_safe()
    {
        await using RunningApp app = await StartAsync(endpoints: a => a.MapGet("/parallel", async (HttpContext context, ILoggerFactory logs) =>
        {
            ILogger logger = logs.CreateLogger(FrameworkContracts.Categories.RateLimiting);
            await Parallel.ForEachAsync(Enumerable.Range(0, 500), (_, _) =>
            {
                logger.Log(LogLevel.Debug, new EventId(1, "RequestRejectedLimitsExceeded"), "x", null, (s, _) => s);
                return ValueTask.CompletedTask;
            });
            return Results.StatusCode(503);
        }));

        Assert.Equal("K503.1", (await app.GetAsync("/parallel")).Rule);
        Assert.Empty(app.Logs.Warnings);
    }
}
