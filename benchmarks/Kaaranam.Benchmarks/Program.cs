// Measures the cost of Kaaranam per request, in memory and without a network.
// Run: dotnet run -c Release --project benchmarks/Kaaranam.Benchmarks --framework net10.0
using System.Diagnostics;
using System.Globalization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

const int Rounds = 15;
const int RequestsPerRound = 4000;
(string Name, string Path)[] scenarios =
[
    ("200, success", "/"), ("404, no route", "/ordrs"), ("401, no credentials", "/secure"), ("400, binding failed", "/count?count=x"),
];

await using WebApplication plain = await StartAsync(useKaaranam: false);
await using WebApplication with = await StartAsync(useKaaranam: true);
await using WebApplication second = await StartAsync(useKaaranam: false);

Console.WriteLine($".NET {Environment.Version}, {Environment.ProcessorCount} cores, median of {Rounds} rounds of {RequestsPerRound} requests");
Console.WriteLine();
Console.WriteLine("| Response | Without | With | Added time | Noise | Added memory |");
Console.WriteLine("| --- | --- | --- | --- | --- | --- |");
foreach ((string name, string path) in scenarios)
{
    WebApplication[] apps = [plain, with, second];
    List<(double Time, double Bytes)>[] results = [[], [], []];
    foreach (WebApplication app in apps)
    {
        await MeasureAsync(app, path); // Warm up.
        await MeasureAsync(app, path);
    }

    // The apps take turns in a changing order, so that a slow moment on the computer does not hit only one of them.
    for (int round = 0; round < Rounds; round++)
    {
        for (int i = 0; i < apps.Length; i++)
        {
            int index = (round + i) % apps.Length;
            results[index].Add(await MeasureAsync(apps[index], path));
        }
    }

    double before = Median(results[0].Select(r => r.Time));
    double after = Median(results[1].Select(r => r.Time));
    double noise = Math.Abs(Median(results[2].Select(r => r.Time)) - before);
    double memory = Median(results[1].Select(r => r.Bytes)) - Median(results[0].Select(r => r.Bytes));
    Console.WriteLine(string.Create(
        CultureInfo.InvariantCulture,
        $"| {name} | {before:F1} µs | {after:F1} µs | {after - before:F1} µs | {noise:F1} µs | {memory:F0} bytes |"));
}

static double Median(IEnumerable<double> values)
{
    double[] sorted = [.. values.Order()];
    return sorted[sorted.Length / 2];
}

static async Task<(double Time, double Bytes)> MeasureAsync(WebApplication app, string path)
{
    TestServer server = app.GetTestServer();
    long bytes = GC.GetTotalAllocatedBytes(precise: true);
    long start = Stopwatch.GetTimestamp();
    for (int i = 0; i < RequestsPerRound; i++)
    {
        await server.SendAsync(context =>
        {
            context.Request.Method = "GET";
            context.Request.Path = path.Split('?')[0];
            context.Request.QueryString = new QueryString(path.Contains('?') ? path[path.IndexOf('?')..] : "");
        });
    }

    double time = Stopwatch.GetElapsedTime(start).TotalMicroseconds / RequestsPerRound;
    return (time, (GC.GetTotalAllocatedBytes(precise: true) - bytes) / (double)RequestsPerRound);
}

// Production, with a log provider that receives entries at the usual level and drops them.
static async Task<WebApplication> StartAsync(bool useKaaranam)
{
    WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
    builder.WebHost.UseTestServer();
    builder.Logging.ClearProviders();
    builder.Logging.SetMinimumLevel(LogLevel.Information).AddFilter("Microsoft", LogLevel.Warning);
    builder.Logging.AddProvider(new DroppingProvider());
    builder.Services.AddAuthentication("Header").AddScheme<AuthenticationSchemeOptions, NoCredentialsHandler>("Header", null);
    builder.Services.AddAuthorization();
    if (useKaaranam)
    {
        builder.Services.AddKaaranam();
    }

    WebApplication app = builder.Build();
    app.MapGet("/", () => "ok");
    app.MapGet("/orders", () => "orders");
    app.MapGet("/count", (int count) => count);
    app.MapGet("/secure", () => "secret").RequireAuthorization();
    await app.StartAsync();
    return app;
}

internal sealed class NoCredentialsHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, System.Text.Encodings.Web.UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync() => Task.FromResult(AuthenticateResult.NoResult());
}

internal sealed class DroppingProvider : ILoggerProvider, ILogger
{
    private static int _length;

    public ILogger CreateLogger(string categoryName) => this;

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        _length = formatter(state, exception).Length;

    public void Dispose()
    {
    }
}
