using System.Data.Common;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Kaaranam.TestApp;

/// <summary>An app with at least one failing endpoint for each rule.</summary>
public static class TestApplication
{
    public const string AllowedOrigin = "https://good.example";

    public static WebApplication Create(TestAppSettings settings)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = settings.IsDevelopment ? "Development" : "Production",
            ApplicationName = typeof(TestApplication).Assembly.GetName().Name,
            ContentRootPath = AppContext.BaseDirectory,
        });
        builder.Configuration.AddInMemoryCollection(settings.Configuration);
        builder.WebHost.UseSetting(WebHostDefaults.PreventHostingStartupKey, "true");

        // The lifetime rule K500.2 needs the failure at request time, not at startup.
        builder.Host.UseDefaultServiceProvider(o =>
        {
            o.ValidateScopes = true;
            o.ValidateOnBuild = false;
        });

        AddServices(builder, settings);
        settings.Services?.Invoke(builder);
        if (settings.UseKaaranam)
        {
            builder.Services.AddKaaranam(settings.Options);
        }

        settings.LateServices?.Invoke(builder);
        WebApplication app = builder.Build();

        switch (settings.Setup)
        {
            case Setup.C or Setup.E:
                app.UseExceptionHandler();
                break;
            case Setup.D:
                app.UseExceptionHandler(_ => { });
                break;
        }

        settings.Before?.Invoke(app);
        if (settings.Pipeline is { } pipeline)
        {
            pipeline(app);
        }
        else
        {
            app.UseRouting();
            app.UseCors();
            app.UseRateLimiter();
            app.UseAuthentication();
            app.UseAuthorization();
            app.UseAntiforgery();
        }

        MapEndpoints(app);
        settings.Endpoints?.Invoke(app);
        return app;
    }

    private static void AddServices(WebApplicationBuilder builder, TestAppSettings settings)
    {
        IServiceCollection services = builder.Services;
        if (settings.ProblemDetails || settings.Setup is Setup.C or Setup.E)
        {
            services.AddProblemDetails();
        }

        if (settings.Setup == Setup.D)
        {
            services.AddExceptionHandler<OwnExceptionHandler>();
        }

        services.AddAuthentication(TestSchemeHandler.Default)
            .AddScheme<AuthenticationSchemeOptions, TestSchemeHandler>(TestSchemeHandler.Default, null)
            .AddScheme<AuthenticationSchemeOptions, TestSchemeHandler>(TestSchemeHandler.Other, null);
        services.AddSingleton<IAuthorizationHandler, MinimumAgeHandler>();
        services.AddAuthorizationBuilder()
            .AddPolicy("manager", p => p.RequireRole("Manager", "Owner"))
            .AddPolicy("claim", p => p.RequireClaim("department", "Finance"))
            .AddPolicy("age", p => p.AddRequirements(new MinimumAgeRequirement()))
            .AddPolicy("two", p => p.RequireRole("Manager").AddRequirements(new MinimumAgeRequirement()))
            .AddPolicy("other", p => p.AddAuthenticationSchemes(TestSchemeHandler.Other).RequireAuthenticatedUser());

        services.AddCors(o =>
        {
            o.AddDefaultPolicy(p => p.WithOrigins(AllowedOrigin).WithMethods("GET").WithHeaders("X-Known"));
            o.AddPolicy("open", p => p.AllowAnyOrigin());
        });
        services.AddControllersWithViews().AddApplicationPart(typeof(TestApplication).Assembly);
        services.AddRazorPages();
        services.AddAntiforgery();
        services.AddValidation();
        services.AddHealthChecks().AddCheck("broken", () => HealthCheckResult.Unhealthy());
        services.AddRateLimiter(o => o.AddFixedWindowLimiter("none", l =>
        {
            l.PermitLimit = 1;
            l.Window = TimeSpan.FromHours(1);
            l.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        }));

        services.AddTransient<NeedsMissingService>();
        services.AddScoped<ScopedThing>();
        services.AddDbContext<ShopContext>(o => o.UseSqlite("Data Source=:memory:").AddInterceptors(new SlowQueries()));
    }

    private static void MapEndpoints(WebApplication app)
    {
        app.MapGet("/", () => "ok");
        app.MapGet("/file", () => Results.Bytes(new byte[2048], "application/octet-stream", "data.bin"));
        app.MapGet("/stream", async (HttpContext context) =>
        {
            for (int i = 0; i < 3; i++)
            {
                await context.Response.WriteAsync("part " + i);
                await context.Response.Body.FlushAsync();
            }
        });

        // 400
        app.MapGet("/count", (int count) => count);
        app.MapGet("/optional", (int? count) => count);
        app.MapGet("/optional-guid", (Guid? id) => id);
        app.MapGet("/optional-day", (DayOfWeek? day) => day);
        app.MapGet("/ids", (int[] ids) => ids.Length);
        app.MapGet("/optional-ids", (int?[] ids) => ids.Length);
        app.MapGet("/pin", (int pin) => pin);
        app.MapPost("/json", (Order order) => order.Quantity);
        app.MapPost("/form", ([FromForm] string name) => name);
        app.MapPost("/form-open", ([FromForm] string name) => name).DisableAntiforgery();
        app.MapGet("/status/{code:int}", (int code) => Results.StatusCode(code));
        app.MapGet("/problem/{code:int}", (int code) => Results.Problem(statusCode: code));
        app.MapGet("/text/{code:int}", (int code) => Results.Text("app text", statusCode: code));

        // 401 and 403
        app.MapGet("/secure", () => "secret").RequireAuthorization();
        app.MapGet("/manager", () => "manager").RequireAuthorization("manager");
        app.MapGet("/claim", () => "claim").RequireAuthorization("claim");
        app.MapGet("/age", () => "age").RequireAuthorization("age");
        app.MapGet("/two", () => "two").RequireAuthorization("two");
        app.MapGet("/other", () => "other").RequireAuthorization("other");

        // 404
        app.MapGet("/products/{id:int}", (int id) => id == 1 ? Results.Ok(id) : Results.NotFound());
        app.MapGet("/customers/{id}/orders", (string id) => id);

        // 503
        app.MapGet("/limited", () => "once").RequireRateLimiting("none");
        app.MapHealthChecks("/health");

        // 500
        app.MapGet("/throw", string () => throw new InvalidOperationException("The store is closed"));
        app.MapGet("/throw-message", string (HttpContext context) =>
            throw new InvalidOperationException(context.Request.Headers["X-Message"].ToString()));
        app.MapGet("/unregistered", (IServiceProvider services) => services.GetRequiredService<NeedsMissingService>().ToString());
        app.MapGet("/unregistered-direct", (IServiceProvider services) => services.GetRequiredService<IMissingService>().ToString());
        app.MapGet("/scoped", () => app.Services.GetRequiredService<ScopedThing>().ToString());
        app.MapGet("/cycle", () =>
        {
            var node = new Node();
            node.Next = node;
            return node;
        });
        app.MapGet("/null", () => LengthOf(null));
        app.MapGet("/wrapped", string () => throw new InvalidOperationException("outer", new AggregateException(new NullReferenceException())));
#pragma warning disable ASP0022 // The conflict is the point: K500.9.
        app.MapGet("/same", () => 1);
        app.MapGet("/same", () => 2);
#pragma warning restore ASP0022
        app.MapGet("/dbcontext", async (ShopContext db) =>
        {
            await db.Database.OpenConnectionAsync();
            await db.Database.ExecuteSqlRawAsync("CREATE TABLE Items (Id INTEGER)");
            await Task.WhenAll(db.Items.CountAsync(), db.Items.CountAsync());
        });
        app.MapGet("/database", async () =>
        {
            await using var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            await using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "SELECT * FROM missing_table";
            await command.ExecuteNonQueryAsync();
        });

        app.MapControllers();
        app.MapRazorPages();
        app.MapPost("/validated", (Order order) => order.Quantity);
    }

    // Not inlined, so that a Release build has the same stack.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static int LengthOf(string? text) => text!.Length;
}

public sealed class ShopContext(DbContextOptions<ShopContext> options) : DbContext(options)
{
    public DbSet<Item> Items => Set<Item>();
}

/// <summary>Keeps the first query running while the second one starts.</summary>
public sealed class SlowQueries : DbCommandInterceptor
{
    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        await Task.Delay(50, cancellationToken);
        return result;
    }
}

public sealed class Item
{
    public int Id { get; set; }
}
