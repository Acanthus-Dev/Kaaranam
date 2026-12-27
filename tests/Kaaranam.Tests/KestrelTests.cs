using System.Net;
using System.Net.Sockets;
using System.Text;
using Kaaranam.TestApp;
using Kaaranam.Tests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;

namespace Kaaranam.Tests;

/// <summary>What only a real server shows.</summary>
public class KestrelTests
{
    private static Task<RunningApp> StartAsync(Setup setup, Action<WebApplication>? pipeline = null) =>
        RunningApp.StartAsync(
            new TestAppSettings
            {
                Setup = setup,
                Pipeline = pipeline,
                Options = o =>
                {
                    o.Masking.Level = MaskingLevel.Off;
                    o.Output.RepeatWindow = TimeSpan.Zero;
                },
                Services = b => b.Services.Configure<KestrelServerOptions>(o =>
                {
                    o.Limits.MaxRequestBodySize = 1000;
                    o.Limits.MaxRequestLineSize = 500;
                    o.Limits.MaxRequestBufferSize = 40_000;
                    o.Limits.MaxRequestHeadersTotalSize = 2000;
                }),
            },
            kestrel: true);

    private static async Task<(string Response, LogEntry Entry)> SendRawAsync(RunningApp app, string request)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, app.Client.BaseAddress!.Port);
        NetworkStream stream = client.GetStream();
        await stream.WriteAsync(Encoding.ASCII.GetBytes(request));
        var buffer = new byte[4096];
        int read = await stream.ReadAsync(buffer);
        for (int i = 0; i < 200 && app.Logs.Explanations.Count == 0; i++)
        {
            await Task.Delay(10);
        }

        await Task.Delay(50); // Time for a second entry, which would be a mistake.
        return (Encoding.ASCII.GetString(buffer, 0, read), Assert.Single(app.Logs.Explanations));
    }

    [Fact]
    public async Task K400_9_malformed_request()
    {
        await using RunningApp app = await StartAsync(Setup.B);

        (string response, LogEntry entry) = await SendRawAsync(app, "GET / HTTP/1.1\r\nHost: localhost\r\nthis is not a header\r\n\r\n");

        Assert.StartsWith("HTTP/1.1 400", response);
        Assert.DoesNotContain("X-Kaaranam", response);
        Assert.Equal("K400.9", entry.Values["RuleId"]);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/missing")]
    public async Task Broken_body_that_the_app_ignored_gives_no_output(string path)
    {
        await using RunningApp app = await RunningApp.StartAsync(
            new TestAppSettings { Setup = Setup.B }, kestrel: true, appLevel: Microsoft.Extensions.Logging.LogLevel.Debug);
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, app.Client.BaseAddress!.Port);
        NetworkStream stream = client.GetStream();

        await stream.WriteAsync(Encoding.ASCII.GetBytes($"GET {path} HTTP/1.1\r\nHost: localhost\r\nTransfer-Encoding: chunked\r\n\r\nnot a chunk\r\n"));
        using var reader = new StreamReader(stream);
        string response = await reader.ReadToEndAsync();

        Assert.DoesNotContain("HTTP/1.1 400", response);
        Assert.Contains(app.Logs.All, e => e.Event.Name == "ConnectionBadRequest");
        Assert.DoesNotContain(app.Logs.Explanations, e => (int)e.Values["StatusCode"]! == 400);
    }

    [Fact]
    public async Task Bad_request_error_from_an_ignored_path_gives_no_output()
    {
        await using RunningApp app = await RunningApp.StartAsync(
            new TestAppSettings
            {
                Setup = Setup.B,
                Options = o => o.IgnoredPaths.Add("/bad"),
                Endpoints = a => a.MapGet("/bad", string () => throw new Microsoft.AspNetCore.Http.BadHttpRequestException("no")),
            },
            kestrel: true);

        Assert.Equal(HttpStatusCode.BadRequest, (await app.Client.GetAsync("/bad")).StatusCode);
        await Task.Delay(50);
        Assert.Empty(app.Logs.Explanations);
    }

    [Theory]
    [InlineData("414", "MaxRequestLineSize")]
    [InlineData("431", "MaxRequestHeadersTotalSize")]
    public async Task K413_1_line_or_headers_too_large(string status, string setting)
    {
        await using RunningApp app = await StartAsync(Setup.B);
        string filler = new('a', 3000);

        (string response, LogEntry entry) = await SendRawAsync(app, status == "414"
            ? $"GET /{filler} HTTP/1.1\r\nHost: localhost\r\n\r\n"
            : $"GET / HTTP/1.1\r\nHost: localhost\r\nX-Big: {filler}\r\n\r\n");

        Assert.StartsWith("HTTP/1.1 " + status, response);
        Assert.Equal("K413.1", entry.Values["RuleId"]);
        Assert.Contains(setting, (string)entry.Values["Fix"]!);
    }

    [Theory]
    [InlineData(Setup.A, "/json")]
    [InlineData(Setup.B, "/json")]
    [InlineData(Setup.C, "/json")]
    [InlineData(Setup.D, "/json")]
    [InlineData(Setup.E, "/json")]
    [InlineData(Setup.A, "/api/orders")]
    [InlineData(Setup.B, "/api/orders")]
    [InlineData(Setup.C, "/api/orders")]
    [InlineData(Setup.D, "/api/orders")]
    [InlineData(Setup.E, "/api/orders")]
    public async Task K413_1_body_too_large(Setup setup, string path)
    {
        await using RunningApp app = await StartAsync(setup);

        Reply reply = await app.PostAsync(path, RequestExtensions.Json($$"""{"product":"{{new string('a', 5000)}}"}"""));
        await Task.Delay(50);

        Assert.Equal("K413.1", reply.Rule);
        Assert.Contains("MaxRequestBodySize", reply.Fix);
        Assert.Single(app.Logs.Explanations);
    }

    [Fact]
    public async Task Unhandled_exception_is_logged_and_the_caller_sees_the_server_s_own_500()
    {
        await using RunningApp app = await StartAsync(Setup.B);

        Reply reply = await app.GetAsync("/throw");

        Assert.Equal(HttpStatusCode.InternalServerError, reply.Status);
        Assert.Equal("", reply.Body);
        Assert.Equal("K500.99", reply.Rule);
        Assert.Null(reply.Header);
        Assert.Contains("TestApplication", reply.Fix);
    }

    [Fact]
    public async Task K403_6_websocket_origin()
    {
        await using RunningApp app = await StartAsync(Setup.B, a =>
        {
            var options = new WebSocketOptions();
            options.AllowedOrigins.Add("https://good.example");
            a.UseWebSockets(options);
            a.UseRouting();
            a.UseAuthorization();
        });

        (string response, LogEntry entry) = await SendRawAsync(
            app,
            "GET / HTTP/1.1\r\nHost: localhost\r\nConnection: Upgrade\r\nUpgrade: websocket\r\n" +
            "Origin: https://bad.example\r\nSec-WebSocket-Version: 13\r\nSec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\n\r\n");

        Assert.StartsWith("HTTP/1.1 403", response);
        Assert.Equal("K403.6", entry.Values["RuleId"]);
        Assert.Equal("Likely", entry.Values["Confidence"]);
    }

    [Fact]
    public async Task Header_and_body_reach_the_caller()
    {
        await using RunningApp app = await StartAsync(Setup.A);

        Reply reply = await app.GetAsync("/secure");

        Assert.Equal("K401.1", reply.Header);
        Assert.Contains("\"rule\":\"K401.1\"", reply.Body);
        Assert.Equal("application/problem+json", reply.Headers["Content-Type"]);
    }

    [Fact]
    public async Task Caller_that_disconnects_gives_no_output()
    {
        var started = new TaskCompletionSource();
        var ended = new TaskCompletionSource();
        await using RunningApp app = await RunningApp.StartAsync(
            new TestAppSettings
            {
                Setup = Setup.B,
                Endpoints = a => a.MapGet("/slow", async (Microsoft.AspNetCore.Http.HttpContext context) =>
                {
                    started.SetResult();
                    try
                    {
                        await Task.Delay(TimeSpan.FromSeconds(20), context.RequestAborted);
                    }
                    finally
                    {
                        ended.SetResult();
                    }
                }),
            },
            kestrel: true);

        using var cancel = new CancellationTokenSource();
        Task<HttpResponseMessage> request = app.Client.GetAsync("/slow", cancel.Token);
        await started.Task;
        await cancel.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        await ended.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await Task.Delay(100);

        Assert.Empty(app.Logs.Kaaranam);
    }
}
