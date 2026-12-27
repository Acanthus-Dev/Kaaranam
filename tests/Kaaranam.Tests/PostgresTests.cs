using Kaaranam.TestApp;
using Kaaranam.Tests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Npgsql;

namespace Kaaranam.Tests;

/// <summary>Needs a real PostgreSQL. Set KAARANAM_TEST_POSTGRES to a connection string, as the Linux CI job does.</summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public static readonly string? ConnectionString = Environment.GetEnvironmentVariable("KAARANAM_TEST_POSTGRES");

    public PostgresFactAttribute()
    {
        if (string.IsNullOrEmpty(ConnectionString))
        {
            Skip = "KAARANAM_TEST_POSTGRES is not set.";
        }
    }
}

public class PostgresTests
{
    private static Task<RunningApp> StartAsync(string connectionString, object value) =>
        RunningApp.StartAsync(new TestAppSettings
        {
            Setup = Setup.C,
            Options = o => o.Masking.Level = MaskingLevel.Off,
            Endpoints = a => a.MapGet("/postgres", async () =>
            {
                await using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();
                await using var command = new NpgsqlCommand("SELECT $1::timestamptz", connection);
                command.Parameters.Add(new NpgsqlParameter { Value = value, NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.TimestampTz });
                await command.ExecuteScalarAsync();
            }),
        });

    [PostgresFact]
    public async Task K500_4_date_that_is_not_utc()
    {
        await using RunningApp app = await StartAsync(PostgresFactAttribute.ConnectionString!, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Local));

        Reply reply = await app.GetAsync("/postgres");

        Assert.Equal("K500.4", reply.Rule);
        Assert.Equal("Certain", reply.Confidence);
    }

    [PostgresFact]
    public async Task Utc_date_gives_no_output()
    {
        await using RunningApp app = await StartAsync(PostgresFactAttribute.ConnectionString!, DateTime.UtcNow);

        Assert.Empty((await app.GetAsync("/postgres")).Explanations);
    }

    [Fact]
    public async Task K500_6_server_that_cannot_be_reached_and_no_password_in_the_output()
    {
        await using RunningApp app = await StartAsync("Host=127.0.0.1;Port=9;Username=u;Password=hunter2-marker;Timeout=2", DateTime.UtcNow);

        Reply reply = await app.GetAsync("/postgres");

        Assert.Equal("K500.6", reply.Rule);
        Assert.DoesNotContain("hunter2-marker", reply.Entry.Message);
    }
}
