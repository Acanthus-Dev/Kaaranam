using Microsoft.AspNetCore.Authorization;

namespace Kaaranam.Evidence;

/// <summary>A Minimal API binding failure, from a log event or its exception form.</summary>
internal sealed record BindingFact(string Event)
{
    public string? ParameterType { get; init; }

    public string? ParameterName { get; init; }

    public string? Value { get; init; }

    public string? Source { get; init; }

    public string? ContentType { get; init; }

    public string? JsonPath { get; init; }

    /// <summary>Tries to read the exception form that Minimal APIs use in Development.</summary>
    public static BindingFact? FromException(Microsoft.AspNetCore.Http.BadHttpRequestException exception)
    {
        foreach ((string name, var pattern) in FrameworkContracts.BindingMessages.All)
        {
            var match = pattern.Match(exception.Message);
            if (match.Success)
            {
                return new BindingFact(name)
                {
                    ParameterType = Value("type"),
                    ParameterName = Value("name"),
                    Value = Value("value"),
                    Source = Value("source"),
                    ContentType = Value("contentType"),
                    JsonPath = (exception.InnerException as System.Text.Json.JsonException)?.Path,
                };

                string? Value(string group) => match.Groups[group] is { Success: true } g ? g.Value : null;
            }
        }

        return null;
    }
}

internal enum AuthenticationOutcome
{
    NoResult,
    Failed,
    Succeeded,
}

internal sealed record AuthenticationFact(string? Scheme, bool IsDefault, AuthenticationOutcome Outcome)
{
    public Exception? Failure { get; init; }

    /// <summary>The scheme reads a cookie, and the request had that cookie.</summary>
    public bool HasCookie { get; init; }
}

internal sealed record FailureReason(string Message, string? Handler);

internal sealed record AuthorizationFact(bool Challenged, bool Forbidden)
{
    public IReadOnlyList<string> PolicySchemes { get; init; } = [];

    /// <summary>In the order the policy lists them.</summary>
    public IReadOnlyList<IAuthorizationRequirement> FailedRequirements { get; init; } = [];

    public IReadOnlyList<FailureReason> Reasons { get; init; } = [];

    /// <summary>The claim type that holds an accepted role, when it is not the type the identity reads roles from.</summary>
    public string? RoleFoundInClaim { get; init; }

    public string? RoleClaimType { get; init; }
}

internal sealed record CorsFact(string? Origin, bool OriginAllowed, bool IsPreflight)
{
    /// <summary>The method or header that the preflight asked for and the policy does not list.</summary>
    public string? NotAllowed { get; init; }

    public bool NotAllowedIsMethod { get; init; }
}

internal sealed record ModelErrorFact(string Field, string Message);

internal sealed record MvcFact(string ResultType, int? StatusCode)
{
    public IReadOnlyList<ModelErrorFact> Errors { get; init; } = [];

    public bool BodyMissing { get; init; }

    public string? BodyParameter { get; init; }

    public bool AntiforgeryFailed { get; init; }

    public bool RequiresHttps { get; init; }
}

/// <summary>A route that fits the path except for one constraint.</summary>
internal sealed record ConstraintMiss(string Route, string Value, string Constraint, string Parameter);

/// <summary>A route that fits the path.</summary>
internal sealed record RouteMatch(string Pattern, IReadOnlyList<string> Methods, IReadOnlyList<string> ContentTypes);

/// <summary>Answers questions about the app's routes for one request.</summary>
internal interface IRouteLookup
{
    ConstraintMiss? FindConstraintMiss();

    CloseRoutes FindCloseRoutes();

    IReadOnlyList<RouteMatch> FindRoutesForPath();
}

/// <param name="Routes">The best suggestions, best first.</param>
/// <param name="AnyAcceptsMethod">Whether one of them accepts the method of the request.</param>
internal sealed record CloseRoutes(IReadOnlyList<string> Routes, bool AnyAcceptsMethod);
