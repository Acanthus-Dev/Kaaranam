using System.Net;
using System.Net.Sockets;
using System.Text;
using Kaaranam.TestApp;
using Kaaranam.Tests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Kaaranam.FrameworkContracts;

namespace Kaaranam.Tests;

/// <summary>Checks the table of log events in docs/FRAMEWORK-CONTRACTS.md against the framework itself.</summary>
public class ContractTests
{
    private static Task<RunningApp> StartAsync(Setup setup, bool kestrel = false) => RunningApp.StartAsync(
        new TestAppSettings
        {
            Setup = setup,
            Services = b => b.Services.Configure<HostFilteringOptions>(o => o.AllowEmptyHosts = false),
            Before = a => a.UseHostFiltering(),
            Endpoints = a =>
            {
                a.MapPost("/plain-form", ([FromForm] string name) => name).DisableAntiforgery();

                // The source generator cannot see into a variable, so this one uses RequestDelegateFactory.
                Delegate handler = ([FromForm] string name) => name;
#pragma warning disable RDG002
                a.MapPost("/runtime-form", handler).DisableAntiforgery();
#pragma warning restore RDG002
            },
        },
        kestrel, LogLevel.Debug);

    private static void AssertEvent(RunningApp app, string category, int id, string name) =>
        Assert.Contains($"{category} {id} {name}", app.Logs.All.Select(e => $"{e.Category} {e.Event.Id} {e.Event.Name}").Distinct());

    [Fact]
    public async Task Events_with_their_ids()
    {
        await using RunningApp app = await StartAsync(Setup.B);
        Assert.Equal("K400.3", (await app.PostAsync("/json", RequestExtensions.Json("{x"))).Rule);
        Assert.Equal("K400.1", (await app.GetAsync("/count?count=x")).Rule);
        Assert.Equal("K400.2", (await app.GetAsync("/count")).Rule);
        Assert.Equal("K415.1", (await app.PostAsync("/json", new ByteArrayContent([1]))).Rule);
        Assert.Equal("K404.3", (await app.GetAsync("/products/2")).Rule);
        Assert.Equal("K400.3", (await app.PostAsync("/api/orders", RequestExtensions.Json("{x"))).Rule);

        string category = app.Logs.All.First(e => e.Event.Name == Events.InvalidJsonRequestBody).Category;
        Assert.Contains(category, new[] { Categories.RequestDelegateFactory, Categories.RequestDelegateGenerator });
        AssertEvent(app, category, 2, Events.InvalidJsonRequestBody);
        AssertEvent(app, category, 3, Events.ParameterBindingFailed);
        AssertEvent(app, category, 4, Events.RequiredParameterNotProvided);
        AssertEvent(app, category, 6, Events.UnexpectedContentType);
        AssertEvent(app, Categories.EndpointMiddleware, 0, Events.ExecutingEndpoint);
        AssertEvent(app, Categories.SystemTextJsonInputFormatter, 1, Events.SystemTextJsonInputException);
    }

    [Fact]
    public async Task Form_events()
    {
        await using RunningApp app = await StartAsync(Setup.B);

        Reply wrongType = await app.PostAsync("/plain-form", new ByteArrayContent([1]));
        Reply generated = await app.PostAsync("/plain-form", null!);
        Reply noBody = await app.PostAsync("/runtime-form", null!);

        Assert.Equal("K415.1", wrongType.Rule);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, wrongType.Status);
        LogEntry logged = Assert.Single(app.Logs.All, e => e.Event.Name == Events.UnexpectedNonFormContentType);
        AssertEvent(app, logged.Category, 7, Events.UnexpectedNonFormContentType);
        Assert.True(noBody.Rule == "K400.4", noBody.Entry.Message);
        AssertEvent(app, Categories.RequestDelegateFactory, 11, Events.UnexpectedRequestWithoutBody);

        // Generated code reads the form without this check. The framework then throws, and no generated name is shown.
        Assert.Equal("K500.99", generated.Rule);
        Assert.DoesNotContain("Generated", generated.Fix);
    }

    [Fact]
    public async Task Developer_page_event()
    {
        await using RunningApp app = await StartAsync(Setup.A);

        await app.GetAsync("/throw");

        AssertEvent(app, Categories.DeveloperExceptionPage, 1, Events.UnhandledException);
    }

    [Fact]
    public async Task Missing_host_and_malformed_request()
    {
        await using RunningApp app = await StartAsync(Setup.B, kestrel: true);

        await SendAsync("GET / HTTP/1.0\r\n\r\n");
        AssertEvent(app, Categories.HostFiltering, 3, Events.RequestRejectedMissingHost);
        LogEntry entry = Assert.Single(app.Logs.Explanations);
        Assert.Equal("K400.8", entry.Values["RuleId"]);
        Assert.Equal("The request has no host name, and AllowedHosts requires one", entry.Values["Why"]);

        await SendAsync("GET / HTTP/1.1\r\nbad header\r\n\r\n");
        AssertEvent(app, Categories.KestrelBadRequests, 17, Events.ConnectionBadRequest);

        async Task SendAsync(string request)
        {
            using var client = new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback, app.Client.BaseAddress!.Port);
            await client.GetStream().WriteAsync(Encoding.ASCII.GetBytes(request));
            using var reader = new StreamReader(client.GetStream());
            Assert.StartsWith("HTTP/1.1 400", await reader.ReadToEndAsync());
        }
    }
}
