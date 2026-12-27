using System.Net;
using System.Net.Http.Headers;
using Kaaranam.TestApp;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Kaaranam.Tests.Infrastructure;

/// <summary>The test app, running in memory or on real Kestrel.</summary>
public sealed class RunningApp : IAsyncDisposable
{
    private RunningApp(WebApplication app, HttpClient client, CapturedLogs logs, bool kestrel)
    {
        App = app;
        Client = client;
        Logs = logs;
        IsKestrel = kestrel;
    }

    public WebApplication App { get; }

    public HttpClient Client { get; }

    public CapturedLogs Logs { get; }

    public bool IsKestrel { get; }

    public static async Task<RunningApp> StartAsync(TestAppSettings? settings = null, bool kestrel = false, LogLevel appLevel = LogLevel.Warning)
    {
        settings ??= new TestAppSettings();
        var logs = new CapturedLogs();
        WebApplication app = TestApplication.Create(new TestAppSettings
        {
            Setup = settings.Setup,
            UseKaaranam = settings.UseKaaranam,
            Options = settings.Options,
            Pipeline = settings.Pipeline,
            Before = settings.Before,
            Endpoints = settings.Endpoints,
            ProblemDetails = settings.ProblemDetails,
            Configuration = settings.Configuration,
            LateServices = settings.LateServices,
            Services = builder =>
            {
                builder.Logging.ClearProviders();
                builder.Logging.AddProvider(logs);
                builder.Logging.SetMinimumLevel(appLevel);
                builder.Logging.AddFilter("Microsoft", appLevel);
                builder.Logging.AddFilter("Kaaranam", LogLevel.Debug);
                if (kestrel)
                {
                    builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
                }
                else
                {
                    builder.WebHost.UseTestServer();
                }

                settings.Services?.Invoke(builder);
            },
        });
        await app.StartAsync();
        HttpClient client = kestrel
            ? new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false }) { BaseAddress = new Uri(app.Urls.First()) }
            : app.GetTestClient();
        return new RunningApp(app, client, logs, kestrel);
    }

    public async Task<Reply> SendAsync(HttpMethod method, string path, Action<HttpRequestMessage>? configure = null)
    {
        using var request = new HttpRequestMessage(method, path);
        configure?.Invoke(request);
        int before = Logs.Explanations.Count;
        try
        {
            using HttpResponseMessage response = await Client.SendAsync(request);
            string body = await response.Content.ReadAsStringAsync();
            await WaitForLogAsync(before, response.StatusCode);
            return new Reply(response.StatusCode, Headers(response), body, Logs.Explanations.Skip(before).ToList(), null);
        }
        catch (Exception exception) when (!IsKestrel)
        {
            // The in-memory server hands an unhandled exception to the caller.
            return new Reply(null, new Dictionary<string, string>(), "", Logs.Explanations.Skip(before).ToList(), exception);
        }
    }

    public Task<Reply> GetAsync(string path, Action<HttpRequestMessage>? configure = null) => SendAsync(HttpMethod.Get, path, configure);

    public Task<Reply> PostAsync(string path, HttpContent? content, Action<HttpRequestMessage>? configure = null) =>
        SendAsync(HttpMethod.Post, path, r =>
        {
            r.Content = content;
            configure?.Invoke(r);
        });

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await App.DisposeAsync();
    }

    /// <summary>On Kestrel the caller can have the response before the log entry is written.</summary>
    private async Task WaitForLogAsync(int before, HttpStatusCode status)
    {
        if (!IsKestrel || (int)status < 400)
        {
            return;
        }

        for (int i = 0; i < 100 && Logs.Explanations.Count == before; i++)
        {
            await Task.Delay(10);
        }
    }

    private static Dictionary<string, string> Headers(HttpResponseMessage response) =>
        response.Headers.Concat(response.Content.Headers).ToDictionary(h => h.Key, h => string.Join(", ", h.Value), StringComparer.OrdinalIgnoreCase);
}

/// <param name="Status">Null when the exception reached the in-memory server.</param>
public sealed record Reply(
    HttpStatusCode? Status, IReadOnlyDictionary<string, string> Headers, string Body, IReadOnlyList<LogEntry> Explanations, Exception? Escaped)
{
    public LogEntry Entry => Assert.Single(Explanations);

    public string Rule => (string)Entry.Values["RuleId"]!;

    public string Confidence => (string)Entry.Values["Confidence"]!;

    public string Why => (string)Entry.Values["Why"]!;

    public string Fix => (string)Entry.Values["Fix"]!;

    public string Linked => (string)Entry.Values["LinkedRules"]!;

    public string? Header => Headers.GetValueOrDefault("X-Kaaranam");
}

public static class RequestExtensions
{
    public static void SignIn(this HttpRequestMessage request, string claims = "name=alice") =>
        request.Headers.Authorization = new AuthenticationHeaderValue("Test", claims);

    public static void Header(this HttpRequestMessage request, string name, string value) =>
        request.Headers.TryAddWithoutValidation(name, value);

    public static StringContent Json(string json) => new(json, System.Text.Encoding.UTF8, "application/json");
}
