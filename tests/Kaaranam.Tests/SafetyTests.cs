using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text.RegularExpressions;
using Kaaranam.TestApp;
using Kaaranam.Tests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Kaaranam.Tests;

/// <summary>Groups 4 and 5 of the test plan: no interference, and no secret in any output.</summary>
public partial class SafetyTests
{
    [GeneratedRegex("00-[0-9a-f]{32}-[0-9a-f]{16}-[0-9]{2}|0H[A-Z0-9]{11}(:[0-9A-F]{8})?")]
    private static partial Regex TraceIds();

    /// <summary>
    /// Removes what differs between two runs of the same app: trace IDs, antiforgery tokens, ports, and the framework's
    /// own lines in a stack trace. The runtime inlines those methods or not, depending on how often they ran before.
    /// </summary>
    private static string Normalize(string body) => Regex.Replace(
        TraceIds().Replace(body, "id"),
        "value=\"CfDJ8[^\"]+\"|127\\.0\\.0\\.1:[0-9]+|^   at (Microsoft|System|lambda_method)[^\n]*\n", "", RegexOptions.Multiline);

    private static readonly (HttpMethod Method, string Path, Action<HttpRequestMessage>? Configure)[] _requests =
    [
        (HttpMethod.Get, "/", null),
        (HttpMethod.Get, "/", r => r.Header("Origin", TestApplication.AllowedOrigin)),
        (HttpMethod.Get, "/", r => r.Header("Origin", "https://bad.example")),
        (HttpMethod.Get, "/file", null),
        (HttpMethod.Get, "/file", r => r.Header("Range", "bytes=0-9")),
        (HttpMethod.Get, "/stream", null),
        (HttpMethod.Head, "/", null),
        (HttpMethod.Get, "/count", null),
        (HttpMethod.Get, "/count?count=x", null),
        (HttpMethod.Post, "/json", r => r.Content = RequestExtensions.Json("{broken")),
        (HttpMethod.Post, "/json", null),
        (HttpMethod.Post, "/json", r => r.Content = new StringContent("x")),
        (HttpMethod.Post, "/form", r => r.Content = new FormUrlEncodedContent([new("name", "x")])),
        (HttpMethod.Post, "/api/orders", r => r.Content = RequestExtensions.Json("""{"quantity":99}""")),
        (HttpMethod.Post, "/validated", r => r.Content = RequestExtensions.Json("""{"quantity":99}""")),
        (HttpMethod.Post, "/open", r => r.Content = new FormUrlEncodedContent([new("Quantity", "99")])),
        (HttpMethod.Get, "/contact", null),
        (HttpMethod.Get, "/api/orders/1", null),
        (HttpMethod.Get, "/api/orders/2", null),
        (HttpMethod.Get, "/api/orders/problem", null),
        (HttpMethod.Get, "/api/orders/pdf-only", r => r.Header("Accept", "application/pdf")),
        (HttpMethod.Get, "/problem/409", null),
        (HttpMethod.Get, "/status/302", null),
        (HttpMethod.Get, "/status/204", null),
        (HttpMethod.Get, "/status/400", null),
        (HttpMethod.Get, "/status/500", null),
        (HttpMethod.Get, "/text/409", null),
        (HttpMethod.Get, "/secure", null),
        (HttpMethod.Get, "/secure", r => r.SignIn()),
        (HttpMethod.Get, "/secure", r => r.SignIn("reject")),
        (HttpMethod.Get, "/manager", r => r.SignIn()),
        (HttpMethod.Get, "/other", r => r.SignIn()),
        (HttpMethod.Get, "/age", r => r.SignIn("fail=reason")),
        (HttpMethod.Get, "/missing", null),
        (HttpMethod.Get, "/products/abc", null),
        (HttpMethod.Get, "/css/site.css", null),
        (HttpMethod.Delete, "/count", null),
        (HttpMethod.Options, "/", r =>
        {
            r.Header("Origin", TestApplication.AllowedOrigin);
            r.Header("Access-Control-Request-Method", "PUT");
        }),
        (HttpMethod.Get, "/limited", null),
        (HttpMethod.Get, "/limited", null),
        (HttpMethod.Get, "/health", null),
        (HttpMethod.Get, "/throw", null),
        (HttpMethod.Get, "/unregistered", null),
        (HttpMethod.Get, "/cycle", null),
        (HttpMethod.Get, "/same", null),
    ];

    public static TheoryData<Setup, bool> Comparisons()
    {
        var data = new TheoryData<Setup, bool>();
        foreach (Setup setup in Enum.GetValues<Setup>())
        {
            data.Add(setup, false);
            data.Add(setup, true);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Comparisons))]
    public async Task App_behaves_the_same_with_and_without_the_package(Setup setup, bool statusCodePages)
    {
        List<string> with = await RecordAsync(true);
        List<string> without = await RecordAsync(false);

        string[] added = [.. Difference(with, without)];
        string[] lost = [.. Difference(without, with)];
        Assert.True(added.Length + lost.Length == 0, "ONLY WITH:\n" + string.Join('\n', added.Take(4)) + "\nONLY WITHOUT:\n" + string.Join('\n', lost.Take(4)));

        static IEnumerable<string> Difference(List<string> left, List<string> right)
        {
            var rest = right.ToList();
            return left.Where(item => !rest.Remove(item)).ToList();
        }

        async Task<List<string>> RecordAsync(bool useKaaranam)
        {
            await using RunningApp app = await RunningApp.StartAsync(
                new TestAppSettings
                {
                    Setup = setup,
                    UseKaaranam = useKaaranam,
                    Before = statusCodePages ? a => a.UseStatusCodePages() : null,
                    Options = o =>
                    {
                        o.Output.ResponseHeader = false;
                        o.Output.ResponseBody = false;
                    },
                },
                kestrel: true,
                appLevel: LogLevel.Information);
            var record = new List<string>();
            foreach ((HttpMethod method, string path, Action<HttpRequestMessage>? configure) in _requests)
            {
                using var request = new HttpRequestMessage(method, path);
                configure?.Invoke(request);
                using HttpResponseMessage response = await app.Client.SendAsync(request);
                string body = await response.Content.ReadAsStringAsync();
                IEnumerable<string> headers = response.Headers.Concat(response.Content.Headers)
                    .Where(h => h.Key is not ("Date" or "Set-Cookie"))
                    .Select(h => h.Key + "=" + string.Join(',', h.Value));

                string normal = Normalize(body);
                headers = headers.Where(h => !normal.Contains("__RequestVerificationToken") || !h.StartsWith("Content-Length"));
                if (setup == Setup.A)
                {
                    // The developer page shows raw headers with the port, whose length can differ.
                    headers = headers.Where(h => !h.StartsWith("Content-Length"));
                }

                record.Add($"{method} {path}\n{(int)response.StatusCode}\n{string.Join('\n', headers)}\n{normal}");
            }

            // The app's own log must not change either.
            await Task.Delay(100);
            record.AddRange(app.Logs.All.Where(e => e.Category is not "Kaaranam" && !e.Category.StartsWith("Microsoft.Hosting") &&
                    !e.Category.StartsWith("Microsoft.AspNetCore.Hosting") && !e.Category.StartsWith("Microsoft.EntityFrameworkCore"))
                .Select(e => $"{e.Category} {e.Level} {e.Event}").Order(StringComparer.Ordinal));
            return record;
        }
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task App_without_authentication_and_cors_behaves_the_same(string environment)
    {
        List<string> with = await RecordAsync(true);
        List<string> without = await RecordAsync(false);

        Assert.Equal(string.Join("\n\n", without), string.Join("\n\n", with));

        async Task<List<string>> RecordAsync(bool useKaaranam)
        {
            WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
            builder.WebHost.UseTestServer();
            builder.Logging.ClearProviders();
            if (useKaaranam)
            {
                builder.Services.AddKaaranam(o =>
                {
                    o.Output.ResponseHeader = false;
                    o.Output.ResponseBody = false;
                });
            }

            await using WebApplication app = builder.Build();
            app.MapGet("/", () => "ok");
            app.MapGet("/count", (int count) => count);
            app.MapGet("/conflict", () => Results.Conflict("text"));
            await app.StartAsync();
            using HttpClient client = app.GetTestClient();
            var record = new List<string>();
            foreach (string path in new[] { "/", "/count?count=1", "/count", "/conflict", "/missing" })
            {
                using HttpResponseMessage response = await client.GetAsync(path);
                string body = Normalize(await response.Content.ReadAsStringAsync());
                record.Add($"{path} {(int)response.StatusCode} {response.Headers} {response.Content.Headers.ContentType} {body}");
            }

            return record;
        }
    }

    [Fact]
    public async Task Thousand_successful_requests_give_no_output()
    {
        await using RunningApp app = await RunningApp.StartAsync();

        for (int i = 0; i < 1000; i++)
        {
            using HttpResponseMessage response = await app.Client.GetAsync("/");
            Assert.False(response.Headers.Contains("X-Kaaranam"));
        }

        Assert.Empty(app.Logs.Kaaranam);
    }

    [Fact]
    public async Task Websocket_works()
    {
        await using RunningApp app = await RunningApp.StartAsync(new TestAppSettings
        {
            Before = a => a.UseWebSockets(),
            Endpoints = a => a.MapGet("/socket", async (HttpContext context) =>
            {
                using WebSocket socket = await context.WebSockets.AcceptWebSocketAsync();
                var buffer = new byte[16];
                WebSocketReceiveResult received = await socket.ReceiveAsync(buffer, context.RequestAborted);
                await socket.SendAsync(buffer.AsMemory(0, received.Count), WebSocketMessageType.Text, true, context.RequestAborted);
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, context.RequestAborted);
            }),
        });

        using WebSocket client = await app.App.GetTestServer().CreateWebSocketClient().ConnectAsync(new Uri("ws://localhost/socket"), default);
        await client.SendAsync("hello"u8.ToArray(), WebSocketMessageType.Text, true, default);
        var answer = new byte[16];
        WebSocketReceiveResult result = await client.ReceiveAsync(answer, default);

        Assert.Equal("hello", System.Text.Encoding.UTF8.GetString(answer, 0, result.Count));
        await client.ReceiveAsync(answer, default);
        Assert.Empty(app.Logs.Kaaranam);
    }

    private const string Jwt = "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiJtYXJrZXItand0In0.bWFya2VyLXNpZ25hdHVyZQ";

    private static readonly string[] _markers =
    [
        "eyJzdWIiOiJtYXJrZXItand0In0", "bWFya2VyLXNpZ25hdHVyZQ", "marker-cookie", "marker-password", "marker-connection",
        "marker-key", "marker-api", "86421357",
    ];

    [Theory]
    [InlineData(Setup.A)]
    [InlineData(Setup.B)]
    [InlineData(Setup.C)]
    [InlineData(Setup.D)]
    [InlineData(Setup.E)]
    public async Task No_secret_in_any_output_at_any_level(Setup setup)
    {
        foreach (MaskingLevel level in Enum.GetValues<MaskingLevel>())
        {
            await using RunningApp app = await RunningApp.StartAsync(new TestAppSettings
            {
                Setup = setup,
                Options = o =>
                {
                    o.Masking.Level = level;
                    o.Output.ResponseHeader = true;
                    o.Output.ResponseBody = true;
                    o.Output.CodeSamples = true;
                    o.Output.RepeatWindow = TimeSpan.Zero;
                },
                Services = b => b.Services.AddKaaranamRule<LeakyRule>(),
            });

            var requests = new List<(HttpMethod, string, Action<HttpRequestMessage>?)>
            {
                (HttpMethod.Get, "/pin?pin=86421357x", null),
                (HttpMethod.Get, "/count?count=" + Jwt, null),
                (HttpMethod.Get, "/reset/" + Jwt, null),
                (HttpMethod.Get, "/products/" + Jwt, null),
                (HttpMethod.Get, "/missing?access_token=" + Jwt, null),
                (HttpMethod.Get, "/secure", r => r.SignIn("reject " + Jwt)),
                (HttpMethod.Get, "/secure", r => r.Header("Authorization", "Bearer " + Jwt)),
                (HttpMethod.Get, "/", r => r.Header("Origin", "https://" + Jwt)),
                (HttpMethod.Get, "/leak", null),
                (HttpMethod.Post, "/json", r => r.Content = RequestExtensions.Json("{\"password\":marker-password}")),
                (HttpMethod.Post, "/api/orders", r => r.Content = RequestExtensions.Json("""{"quantity":99,"password":"marker-password"}""")),
                (HttpMethod.Post, "/open", r => r.Content = new FormUrlEncodedContent([new("Quantity", Jwt), new("Password", "m-p")])),
            };
            foreach (string message in new[]
            {
                $"IDX10511: Signature validation failed. token: '{Jwt}'.",
                "Login failed for Server=db;User Id=sa;Password=marker-connection;",
                "Cookie: session=marker-cookie",
                "-----BEGIN PRIVATE KEY-----marker-key-----END PRIVATE KEY-----",
                "{\"api_key\":\"marker-api\",\"password\":\"marker-password\"}",
            })
            {
                requests.Add((HttpMethod.Get, "/throw-message", r => r.Header("X-Message", message)));
            }

            foreach ((HttpMethod method, string path, Action<HttpRequestMessage>? configure) in requests)
            {
                Reply reply = await app.SendAsync(method, path, r =>
                {
                    r.Header("Cookie", "session=marker-cookie");
                    configure?.Invoke(r);
                });
                string kaaranamField = Regex.Match(reply.Body, "\"kaaranam\":.*", RegexOptions.Singleline).Value;
                AssertClean(kaaranamField + reply.Header, $"{path} at {level}");
            }

            Assert.True(app.Logs.Explanations.Count >= requests.Count - 1, $"only {app.Logs.Explanations.Count} explanations");
            foreach (LogEntry entry in app.Logs.Kaaranam)
            {
                AssertClean(entry.Message + string.Join('|', entry.Values.Select(v => v.Key + "=" + v.Value)) + entry.Exception, "log at " + level);
            }
        }

        static void AssertClean(string output, string where)
        {
            foreach (string marker in _markers)
            {
                Assert.False(output.Contains(marker, StringComparison.OrdinalIgnoreCase), $"{marker} leaked in {where}: {output}");
            }
        }
    }

    private sealed class LeakyRule : IResponseRule
    {
        public string Id => "LEAK.1";

        public Explanation? Explain(ResponseEvidence evidence) => evidence.Path == "/leak"
            ? Explanation.Certain("The key was api_key=marker-api", "Use Bearer " + Jwt, "client.SetToken(\"" + Jwt + "\")")
            : null;
    }
}
