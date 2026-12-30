using System.Net;
using Kaaranam.TestApp;
using Kaaranam.Tests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Kaaranam.FrameworkContracts;

namespace Kaaranam.Tests;

/// <summary>The framework's own request timeout (K504.1), next to endpoints that return the same status themselves.</summary>
public class TimeoutTests
{
    private const string Why = "The app's own request timeout stopped GET /slow before it was finished";

    /// <param name="handlerInside">Calls UseExceptionHandler after UseRequestTimeouts, which hides the timeout.</param>
    private static Task<RunningApp> StartAsync(
        Setup setup, bool handlerInside = false, int? status = null, bool kestrel = false,
        Action<KaaranamOptions>? options = null, LogLevel appLevel = LogLevel.Warning,
        Action<WebApplication>? endpoints = null, Action<WebApplication>? between = null) =>
        RunningApp.StartAsync(
            new TestAppSettings
            {
                Setup = setup,
                Options = o =>
                {
                    o.Output.ResponseHeader = true;
                    o.Output.RepeatWindow = TimeSpan.Zero;
                    options?.Invoke(o);
                },
                Services = b => b.Services.AddRequestTimeouts(o => o.AddPolicy("short", new RequestTimeoutPolicy
                {
                    Timeout = TimeSpan.FromMilliseconds(100),
                    TimeoutStatusCode = status,
                })),
                Pipeline = a =>
                {
                    a.UseRouting();
                    a.UseRequestTimeouts();
                    between?.Invoke(a);
                    if (handlerInside)
                    {
                        a.UseExceptionHandler("/status/500");
                    }

                    a.UseCors();
                    a.UseRateLimiter();
                    a.UseAuthentication();
                    a.UseAuthorization();
                    a.UseAntiforgery();
                },
                Endpoints = a =>
                {
                    a.MapGet("/slow", async (CancellationToken stop) => await Task.Delay(Timeout.Infinite, stop))
                        .WithRequestTimeout("short");
                    endpoints?.Invoke(a);
                },
            },
            kestrel, appLevel);

    [Theory]
    [InlineData(Setup.A)]
    [InlineData(Setup.B)]
    [InlineData(Setup.C)]
    [InlineData(Setup.D)]
    [InlineData(Setup.E)]
    public async Task Timeout_is_not_blamed_on_the_endpoint(Setup setup)
    {
        foreach (bool kestrel in new[] { false, true })
        {
            await using RunningApp app = await StartAsync(setup, kestrel: kestrel);

            Reply reply = await app.GetAsync("/slow");

            Assert.Equal(HttpStatusCode.GatewayTimeout, reply.Status);
            Assert.Equal("K504.1", reply.Rule);
            Assert.Equal("K504.1", reply.Header);
            Assert.Equal("Certain", reply.Confidence);
            Assert.Equal(Why, reply.Why);
            Assert.Contains("WithRequestTimeout", reply.Fix);
        }
    }

    [Theory]
    [InlineData(503)]
    [InlineData(408)]
    [InlineData(404)]
    [InlineData(400)]
    public async Task Status_of_the_timeout_can_be_changed(int status)
    {
        await using RunningApp app = await StartAsync(Setup.C, status: status);

        Reply reply = await app.GetAsync("/slow");

        Assert.Equal(status, (int?)reply.Status);
        Assert.Equal("K504.1", reply.Rule);
        Assert.Equal("Certain", reply.Confidence);
    }

    [Theory]
    [InlineData(Setup.A)]
    [InlineData(Setup.B)]
    [InlineData(Setup.C)]
    [InlineData(Setup.D)]
    [InlineData(Setup.E)]
    public async Task Timeout_hidden_by_a_later_exception_handler(Setup setup)
    {
        await using RunningApp app = await StartAsync(setup, handlerInside: true);

        Reply reply = await app.GetAsync("/slow");

        Assert.Equal(499, (int?)reply.Status);
        Assert.Equal("K504.1", reply.Rule);
        Assert.Equal("K504.1", reply.Header);
        Assert.Equal("Likely", reply.Confidence);
        Assert.Equal(Why, reply.Why);
        Assert.StartsWith("Call UseExceptionHandler() before UseRequestTimeouts()", reply.Fix);
    }

    [Theory]
    [InlineData(504, false)]
    [InlineData(499, false)]
    [InlineData(504, true)]
    [InlineData(499, true)]
    public async Task Endpoint_that_returns_the_status_itself(int status, bool handlerInside)
    {
        await using RunningApp app = await StartAsync(Setup.C, handlerInside);

        Reply reply = await app.GetAsync("/status/" + status);

        Assert.Equal("KAPP.1", reply.Rule);
        Assert.Equal($"GET /status/{{code:int}} returned {status} itself", reply.Why);
    }

    [Fact]
    public async Task Endpoint_that_handles_the_timeout_itself()
    {
        await using RunningApp app = await StartAsync(Setup.C, endpoints: a =>
            a.MapGet("/handled", async (CancellationToken stop) =>
            {
                try
                {
                    await Task.Delay(Timeout.Infinite, stop);
                }
                catch (OperationCanceledException)
                {
                }

                return Results.StatusCode(504);
            }).WithRequestTimeout("short"));

        Assert.Equal("KAPP.1", (await app.GetAsync("/handled")).Rule);
    }

    [Fact]
    public async Task Timeout_without_an_endpoint()
    {
        await using RunningApp app = await RunningApp.StartAsync(new TestAppSettings
        {
            Setup = Setup.B,
            Services = b => b.Services.AddRequestTimeouts(o =>
                o.DefaultPolicy = new RequestTimeoutPolicy { Timeout = TimeSpan.FromMilliseconds(100) }),
            Pipeline = a =>
            {
                a.UseRouting();
                a.UseRequestTimeouts();
                a.Use((HttpContext context, RequestDelegate _) => Task.Delay(Timeout.Infinite, context.RequestAborted));
            },
        });

        Reply reply = await app.GetAsync("/nowhere");

        Assert.Equal("K504.1", reply.Rule);
        Assert.Equal("The app's own request timeout stopped the request before it was finished", reply.Why);
    }

    [Fact]
    public async Task Real_exception_before_the_timeout_is_still_explained()
    {
        await using RunningApp app = await StartAsync(Setup.C, handlerInside: true, endpoints: a =>
            a.MapGet("/fails", string () => throw new InvalidOperationException("The store is closed")).WithRequestTimeout("short"));

        Assert.Equal("K500.99", (await app.GetAsync("/fails")).Rule);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Nothing_is_written_when_the_caller_has_left(bool handlerInside)
    {
        var started = new TaskCompletionSource();
        var ended = new TaskCompletionSource();
        await using RunningApp app = await StartAsync(Setup.C, handlerInside, kestrel: true, appLevel: LogLevel.Debug, endpoints: a =>
            a.MapGet("/waiting", async (CancellationToken stop) =>
            {
                started.SetResult();
                try
                {
                    await Task.Delay(Timeout.Infinite, stop);
                }
                finally
                {
                    ended.SetResult();
                }
            }).WithRequestTimeout(TimeSpan.FromMinutes(1)));

        using var leave = new CancellationTokenSource();
        Task call = app.Client.GetAsync("/waiting", leave.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await leave.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
        await ended.Task.WaitAsync(TimeSpan.FromSeconds(10));
        for (int i = 0; i < 500 && !app.Logs.All.Any(e => e.Event.Name == Events.RequestAborted); i++)
        {
            await Task.Delay(10);
        }

        // The exception handler has seen the request, so the entry would follow at once.
        Assert.Contains(app.Logs.All, e => e.Event.Name == Events.RequestAborted);
        await Task.Delay(200);
        Assert.Empty(app.Logs.Explanations);
    }

    [Fact]
    public async Task A_disabled_rule_does_not_blame_the_endpoint_again()
    {
        await using RunningApp app = await StartAsync(Setup.C, options: o => o.DisabledRules.Add("K504.1"));

        Reply reply = await app.GetAsync("/slow");

        Assert.Equal("KNONE", reply.Rule);
        Assert.Contains("stopped at: Timeout", (string)reply.Entry.Values["Evidence"]!);
    }

    [Fact]
    public async Task Events_with_their_ids()
    {
        await using RunningApp outside = await StartAsync(Setup.C, appLevel: LogLevel.Debug);
        await outside.GetAsync("/slow");
        LogEntry timeout = Assert.Single(outside.Logs.All, e => e.Event.Name == Events.TimeoutExceptionHandled);
        Assert.Equal((Categories.RequestTimeouts, 1, LogLevel.Warning), (timeout.Category, timeout.Event.Id, timeout.Level));

        await using RunningApp inside = await StartAsync(Setup.C, handlerInside: true, appLevel: LogLevel.Debug);
        await inside.GetAsync("/slow");
        LogEntry aborted = Assert.Single(inside.Logs.All, e => e.Event.Name == Events.RequestAborted);
        Assert.Equal((Categories.ExceptionHandler, 4, LogLevel.Debug), (aborted.Category, aborted.Event.Id, aborted.Level));
        Assert.DoesNotContain(inside.Logs.All, e => e.Event.Name == Events.TimeoutExceptionHandled);
    }
}
