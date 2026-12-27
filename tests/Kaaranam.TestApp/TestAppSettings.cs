namespace Kaaranam.TestApp;

/// <summary>The setups in docs/TESTING.md.</summary>
public enum Setup
{
    /// <summary>Development, with the default developer page.</summary>
    A,

    /// <summary>Production, without exception handling.</summary>
    B,

    /// <summary>Production, with UseExceptionHandler and problem details.</summary>
    C,

    /// <summary>Production, with an IExceptionHandler that handles the error itself.</summary>
    D,

    /// <summary>Development, with UseExceptionHandler and problem details.</summary>
    E,
}

public sealed class TestAppSettings
{
    public Setup Setup { get; init; } = Setup.A;

    /// <summary>When false, the app is built without the package, to compare the two.</summary>
    public bool UseKaaranam { get; init; } = true;

    public Action<KaaranamOptions>? Options { get; init; }

    /// <summary>Runs before AddKaaranam.</summary>
    public Action<WebApplicationBuilder>? Services { get; init; }

    /// <summary>Runs after AddKaaranam.</summary>
    public Action<WebApplicationBuilder>? LateServices { get; init; }

    /// <summary>Replaces the middleware between exception handling and the endpoints.</summary>
    public Action<WebApplication>? Pipeline { get; init; }

    /// <summary>Middleware placed before the rest of the pipeline.</summary>
    public Action<WebApplication>? Before { get; init; }

    /// <summary>Extra endpoints.</summary>
    public Action<WebApplication>? Endpoints { get; init; }

    public bool ProblemDetails { get; init; }

    public Dictionary<string, string?> Configuration { get; init; } = [];

    public bool IsDevelopment => Setup is Setup.A or Setup.E;
}
