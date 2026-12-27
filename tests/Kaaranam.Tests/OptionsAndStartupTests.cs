using Kaaranam.TestApp;
using Kaaranam.Tests.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Kaaranam.Tests;

public class OptionsAndStartupTests
{
    private static KaaranamOptions Resolve(
        string environment, Dictionary<string, string?>? configuration = null, Action<KaaranamOptions>? configure = null)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.Configuration.AddInMemoryCollection(configuration ?? []);
        builder.Services.AddKaaranam(configure);
        using WebApplication app = builder.Build();
        return app.Services.GetRequiredService<IOptions<KaaranamOptions>>().Value;
    }

    [Theory]
    [InlineData("Development", true)]
    [InlineData("Staging", false)]
    [InlineData("Production", false)]
    public void Defaults_follow_the_environment(string environment, bool development)
    {
        KaaranamOptions options = Resolve(environment);

        Assert.True(options.Enabled);
        Assert.True(options.Output.Log);
        Assert.False(options.Output.Hints);
        Assert.Equal(development, options.Output.ResponseHeader);
        Assert.Equal(development, options.Output.ResponseBody);
        Assert.Equal(development, options.Output.CodeSamples);
        Assert.Equal(development ? TimeSpan.Zero : TimeSpan.FromSeconds(60), options.Output.RepeatWindow);
        Assert.Equal(development ? MaskingLevel.Standard : MaskingLevel.Strict, options.Masking.Level);
    }

    [Fact]
    public void Configuration_wins_over_defaults_and_code_wins_over_configuration()
    {
        var configuration = new Dictionary<string, string?>
        {
            ["Kaaranam:Output:ResponseBody"] = "false",
            ["Kaaranam:Output:ResponseHeader"] = "false",
            ["Kaaranam:Output:RepeatWindow"] = "00:00:05",
            ["Kaaranam:Masking:Level"] = "strict",
            ["Kaaranam:Masking:Fields:0"] = "fromConfiguration",
            ["Kaaranam:IgnoredPaths:0"] = "/health",
            ["Kaaranam:IgnoredStatusCodes:0"] = "404",
        };

        KaaranamOptions options = Resolve("Development", configuration, o =>
        {
            o.Output.ResponseHeader = true;
            o.Masking.Fields.Add("fromCode");
            o.IgnoredPaths.Add("/metrics");
        });

        Assert.False(options.Output.ResponseBody);
        Assert.True(options.Output.ResponseHeader);
        Assert.Equal(TimeSpan.FromSeconds(5), options.Output.RepeatWindow);
        Assert.Equal(MaskingLevel.Strict, options.Masking.Level);
        Assert.Contains("password", options.Masking.Fields);
        Assert.Contains("fromConfiguration", options.Masking.Fields);
        Assert.Contains("fromCode", options.Masking.Fields);
        Assert.Equal(["/health", "/metrics"], options.IgnoredPaths);
        Assert.Equal([404], options.IgnoredStatusCodes);
    }

    [Fact]
    public async Task Bad_settings_are_warnings()
    {
        await using RunningApp app = await RunningApp.StartAsync(new TestAppSettings
        {
            Configuration = new()
            {
                ["Kaaranam:Masking:Level"] = "Loud",
                ["Kaaranam:IgnoredStatusCodes:0"] = "many",
            },
            Options = o =>
            {
                o.DisabledRules.Add("K123.4");
                o.Masking.Patterns.Add("(");
            },
        });

        Assert.Equal(4, app.Logs.Warnings.Count);
        Assert.Contains(app.Logs.Warnings, w => w.Message.Contains("Masking:Level"));
        Assert.Contains(app.Logs.Warnings, w => w.Message.Contains("IgnoredStatusCodes"));
        Assert.Contains(app.Logs.Warnings, w => w.Message.Contains("K123.4"));
        Assert.Contains(app.Logs.Warnings, w => w.Message.Contains("regular expression"));
    }

    [Theory]
    [InlineData("ResponseHeader", "header")]
    [InlineData("ResponseBody", "body")]
    public async Task Visible_output_outside_development_is_a_warning(string option, string word)
    {
        var configuration = new Dictionary<string, string?> { ["Kaaranam:Output:" + option] = "true" };
        await using RunningApp production = await RunningApp.StartAsync(new TestAppSettings { Setup = Setup.B, Configuration = configuration });
        await using RunningApp development = await RunningApp.StartAsync(new TestAppSettings { Setup = Setup.A, Configuration = configuration });

        Assert.Contains($"visible to callers in the response {word}", Assert.Single(production.Logs.Warnings).Message);
        Assert.Empty(development.Logs.Warnings);
    }

    [Fact]
    public async Task Ignored_paths_and_status_codes_give_no_output()
    {
        await using RunningApp app = await RunningApp.StartAsync(new TestAppSettings
        {
            Options = o =>
            {
                o.IgnoredPaths.Add("api/");
                o.IgnoredStatusCodes.Add(418);
            },
        });

        Assert.Empty((await app.GetAsync("/api/orders/2")).Explanations);
        Assert.Empty((await app.GetAsync("/status/418")).Explanations);
        Assert.Single((await app.GetAsync("/apis")).Explanations);
    }

    [Fact]
    public async Task Disabled_package_does_nothing()
    {
        await using RunningApp app = await RunningApp.StartAsync(new TestAppSettings { Options = o => o.Enabled = false });

        Reply reply = await app.GetAsync("/secure");

        Assert.Empty(app.Logs.Kaaranam);
        Assert.Null(reply.Header);
        Assert.Equal("", reply.Body);
    }

    [Fact]
    public async Task Second_call_changes_nothing()
    {
        await using RunningApp app = await RunningApp.StartAsync(new TestAppSettings { LateServices = b => b.Services.AddKaaranam() });

        Reply reply = await app.GetAsync("/secure", r => r.Header("Origin", "https://bad.example"));

        Assert.Equal("K401.1", reply.Rule);
        Assert.Equal("K401.1, KCORS.1", reply.Header);
        Assert.Empty(app.Logs.Warnings);
        Assert.Single(app.App.Services.GetServices<IStartupFilter>().OfType<Hosting.KaaranamStartupFilter>());
    }

    private static async Task<(WebApplication App, CapturedLogs Logs)> StartPlainAsync(Action<WebApplicationBuilder> services)
    {
        var logs = new CapturedLogs();
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(logs);
        builder.WebHost.UseTestServer();
        services(builder);
        WebApplication app = builder.Build();
        app.MapGet("/", () => "ok");
        await app.StartAsync();
        return (app, logs);
    }

    [Fact]
    public async Task App_without_authentication_starts_without_a_warning_and_gains_no_services()
    {
        (WebApplication app, CapturedLogs logs) = await StartPlainAsync(b => b.Services.AddKaaranam());
        await using (app)
        {
            Assert.Empty(logs.Kaaranam);
            Assert.Null(app.Services.GetService<ICorsService>());
            Assert.Null(app.Services.GetService<IAuthorizationMiddlewareResultHandler>());
            Assert.Null(app.Services.GetService<IProblemDetailsService>());
        }
    }

    [Fact]
    public async Task Calling_AddKaaranam_too_early_gives_one_clear_warning()
    {
        (WebApplication app, CapturedLogs logs) = await StartPlainAsync(b =>
        {
            b.Services.AddKaaranam();
            b.Services.AddAuthentication();
            b.Services.AddAuthorization();
            b.Services.AddCors();
        });
        await using (app)
        {
            string message = Assert.Single(logs.Kaaranam).Message;
            Assert.Contains("authentication, authorization, CORS", message);
            Assert.Contains("Move AddKaaranam() below AddAuthentication(), AddAuthorization(), AddCors()", message);
        }
    }

    [Fact]
    public async Task Removed_log_listener_is_part_of_the_warning_and_rules_still_work()
    {
        var logs = new CapturedLogs();
        (WebApplication app, _) = await StartPlainAsync(b =>
        {
            b.Services.AddKaaranam();
            b.Logging.ClearProviders();
            b.Logging.AddProvider(logs);
        });
        await using (app)
        {
            Assert.Contains("framework logs", Assert.Single(logs.Kaaranam).Message);
            await app.GetTestClient().GetAsync("/missing");
            Assert.Equal("K404.1", Assert.Single(logs.Explanations).Values["RuleId"]);
        }
    }
}
