using Kaaranam.Evidence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;

namespace Kaaranam;

/// <summary>
/// Read-only facts about one request and its response. Never contains tokens, cookies or bodies.
/// Do not keep it after <see cref="IResponseRule.Explain"/> returns.
/// </summary>
public sealed class ResponseEvidence
{
    internal ResponseEvidence()
    {
    }

    /// <summary>The status code of the response.</summary>
    public int StatusCode { get; internal init; }

    /// <summary>The request method.</summary>
    public string Method { get; internal init; } = "";

    /// <summary>The request path, without the query string. It may contain personal data.</summary>
    public string Path { get; internal init; } = "";

    /// <summary>The route pattern of the matched endpoint, such as <c>/orders/{id}</c>.</summary>
    public string? RoutePattern { get; internal init; }

    /// <summary>The display name of the app's endpoint, if one was matched.</summary>
    public string? EndpointName { get; internal init; }

    /// <summary>Whether the app's endpoint was run.</summary>
    public bool EndpointRan { get; internal init; }

    /// <summary>The exception behind the response, if there was one. Its message may contain secrets.</summary>
    public Exception? Exception { get; internal init; }

    /// <summary>The authentication schemes that were asked to identify the caller.</summary>
    public IReadOnlyList<string> AuthenticationSchemes =>
        [.. Authentication.Select(a => a.Scheme).OfType<string>().Distinct(StringComparer.Ordinal)];

    /// <summary>Whether a scheme found credentials and rejected them.</summary>
    public bool AuthenticationFailed => Authentication.Any(a => a.Outcome == AuthenticationOutcome.Failed);

    /// <summary>Whether the caller was asked to sign in.</summary>
    public bool Challenged => AuthenticationChallenged || Authorization is { Challenged: true };

    /// <summary>Whether authorization refused a caller who is signed in.</summary>
    public bool Forbidden => Authorization is { Forbidden: true };

    /// <summary>The authorization requirements that were not met, for a refused caller.</summary>
    public IReadOnlyList<IAuthorizationRequirement> FailedRequirements => Authorization?.FailedRequirements ?? [];

    /// <summary>The <c>Origin</c> header of the request.</summary>
    public string? Origin { get; internal init; }

    /// <summary>Whether the CORS policy allows the origin, or <see langword="null"/> if CORS was not evaluated.</summary>
    public bool? OriginAllowed => Cors?.OriginAllowed;

    /// <summary>The framework's name for a binding failure, such as <c>ParameterBindingFailed</c>.</summary>
    public string? BindingFailure => Binding?.Event;

    // Facts for the built-in rules only.

    internal IReadOnlyList<AuthenticationFact> Authentication { get; init; } = [];

    internal bool AuthenticationChallenged { get; init; }

    internal string? DefaultScheme { get; init; }

    internal AuthorizationFact? Authorization { get; init; }

    internal CorsFact? Cors { get; init; }

    internal bool NoCorsPolicy { get; init; }

    internal BindingFact? Binding { get; init; }

    internal MvcFact? Mvc { get; init; }

    internal IReadOnlyList<ModelErrorFact>? ValidationErrors { get; init; }

    internal bool InvalidMvcJson { get; init; }

    internal bool NoFormatter { get; init; }

    internal bool RateLimited { get; init; }

    /// <summary>The framework's request timeout ended the request.</summary>
    internal bool TimedOut { get; init; }

    /// <summary>The exception handler reported that the caller has left, but the caller is still there.</summary>
    internal bool WronglyAborted { get; init; }

    internal bool HostRejected { get; init; }

    internal string? RejectedHost { get; init; }

    internal bool RejectedByServer { get; init; }

    internal bool ExceptionEscaped { get; init; }

    /// <summary>The display name, also for an endpoint that routing put in place of the app's endpoint.</summary>
    internal string? MatchedEndpoint { get; init; }

    internal bool HasAuthorizationHeader { get; init; }

    internal bool IsPreflight { get; init; }

    internal bool IsWebSocketRequest { get; init; }

    internal bool IsHttps { get; init; }

    internal bool IsSameOrigin { get; init; }

    internal string? Accept { get; init; }

    internal string? ContentType { get; init; }

    /// <summary>Minimal API validation runs before the handler of this endpoint.</summary>
    internal bool HasMinimalValidation { get; init; }

    internal string? AllowedMethods { get; init; }

    /// <summary>The error of an invalid antiforgery result; null if there was no such result.</summary>
    internal Exception? AntiforgeryError { get; init; }

    internal bool AntiforgeryInvalid { get; init; }

    internal IRouteLookup? Routes { get; init; }

    internal bool RoutingReplacedEndpoint => FrameworkContracts.BuiltInEndpoints.ReplacesAppEndpoint(MatchedEndpoint);

    /// <summary>The exception that carries a client error, whatever the status of the response.</summary>
    internal BadHttpRequestException? BadRequest => Exception as BadHttpRequestException;

    /// <summary>The status the framework meant to send. .NET 10's exception handler turns bad requests into a 500.</summary>
    internal int IntendedStatusCode => BadRequest?.StatusCode ?? StatusCode;

    internal bool IsError => StatusCode >= 400 || ExceptionEscaped;
}
