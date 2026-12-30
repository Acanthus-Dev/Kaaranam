using System.Text.RegularExpressions;

namespace Kaaranam;

/// <summary>
/// Every ASP.NET Core event name, category and message that Kaaranam relies on.
/// Keep this in step with docs/FRAMEWORK-CONTRACTS.md.
/// </summary>
internal static partial class FrameworkContracts
{
    public static class Categories
    {
        public const string RequestDelegateFactory = "Microsoft.AspNetCore.Http.RequestDelegateFactory";
        public const string RequestDelegateGenerator = "Microsoft.AspNetCore.Http.RequestDelegateGenerator.RequestDelegateGenerator";
        public const string ObjectResultExecutor = "Microsoft.AspNetCore.Mvc.Infrastructure.ObjectResultExecutor";
        public const string DeveloperExceptionPage = "Microsoft.AspNetCore.Diagnostics.DeveloperExceptionPageMiddleware";
        public const string SystemTextJsonInputFormatter = "Microsoft.AspNetCore.Mvc.Formatters.SystemTextJsonInputFormatter";
        public const string RateLimiting = "Microsoft.AspNetCore.RateLimiting.RateLimitingMiddleware";
        public const string Cors = "Microsoft.AspNetCore.Cors.Infrastructure.CorsMiddleware";
        public const string HostFiltering = "Microsoft.AspNetCore.HostFiltering.HostFilteringMiddleware";
        public const string EndpointMiddleware = "Microsoft.AspNetCore.Routing.EndpointMiddleware";
        public const string EndpointRoutingMiddleware = "Microsoft.AspNetCore.Routing.EndpointRoutingMiddleware";
        public const string RequestTimeouts = "Microsoft.AspNetCore.Http.Timeouts.RequestTimeoutsMiddleware";
        public const string ExceptionHandler = "Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware";
        public const string KestrelBadRequests = "Microsoft.AspNetCore.Server.Kestrel.BadRequests";
    }

    public static class StackFrames
    {
        /// <summary>Kestrel reads what is left of a body after the response was sent. An error there rejects nothing.</summary>
        public const string KestrelBodyDrain = "ConsumeAsync";
    }

    public static class Events
    {
        public const string RequestBodyIOException = "RequestBodyIOException";
        public const string InvalidJsonRequestBody = "InvalidJsonRequestBody";
        public const string ParameterBindingFailed = "ParameterBindingFailed";
        public const string RequiredParameterNotProvided = "RequiredParameterNotProvided";
        public const string ImplicitBodyNotProvided = "ImplicitBodyNotProvided";
        public const string UnexpectedContentType = "UnexpectedContentType";
        public const string UnexpectedNonFormContentType = "UnexpectedNonFormContentType";
        public const string InvalidFormRequestBody = "InvalidFormRequestBody";
        public const string InvalidAntiforgeryToken = "InvalidAntiforgeryToken";
        public const string FormDataMappingFailed = "FormDataMappingFailed";
        public const string UnexpectedRequestWithoutBody = "UnexpectedRequestWithoutBody";
        public const string NoFormatter = "NoFormatter";
        public const string SystemTextJsonInputException = "SystemTextJsonInputException";
        public const string RequestRejectedLimitsExceeded = "RequestRejectedLimitsExceeded";
        public const string NoCorsPolicyFound = "NoCorsPolicyFound";
        public const string NoAllowedHostMatched = "NoAllowedHostMatched";
        public const string RequestRejectedMissingHost = "RequestRejectedMissingHost";
        public const string UnhandledException = "UnhandledException";
        public const string ExecutingEndpoint = "ExecutingEndpoint";
        public const string TimeoutExceptionHandled = "TimeoutExceptionHandled";
        public const string RequestAborted = "RequestAborted";
        public const string ConnectionBadRequest = "ConnectionBadRequest";
    }

    /// <summary>Display names of endpoints that routing puts in place of the app's endpoint.</summary>
    public static class BuiltInEndpoints
    {
        public const string MethodNotAllowed = "405 HTTP Method Not Supported";
        public const string UnsupportedMediaType = "415 HTTP Unsupported Media Type";
        public const string UnsupportedEncoding = "406 HTTP Unsupported Encoding";
        public const string HealthChecks = "Health checks";

        public static bool ReplacesAppEndpoint(string? displayName) =>
            displayName is MethodNotAllowed or UnsupportedMediaType or UnsupportedEncoding;
    }

    /// <summary>The Minimal API source generator puts its code in the app's assembly, under this namespace.</summary>
    public const string GeneratedEndpointNamespace = "Microsoft.AspNetCore.Http.Generated";

    public const string CsrfValidationExceptionName = "CsrfValidationException";
    public const string AmbiguousMatchExceptionName = "Microsoft.AspNetCore.Routing.Matching.AmbiguousMatchException";

    /// <summary>
    /// The exception forms of the binding events. In Development, Minimal APIs throw these instead of logging.
    /// </summary>
    public static class BindingMessages
    {
        public static readonly (string Event, Regex Pattern)[] All =
        [
            (Events.InvalidJsonRequestBody, InvalidJson()),
            (Events.ParameterBindingFailed, BindingFailed()),
            (Events.RequiredParameterNotProvided, Required()),
            (Events.ImplicitBodyNotProvided, ImplicitBody()),
            (Events.UnexpectedContentType, ContentType()),
            (Events.UnexpectedNonFormContentType, FormContentType()),
            (Events.InvalidAntiforgeryToken, Antiforgery()),
            (Events.UnexpectedRequestWithoutBody, WithoutBody()),
            (Events.FormDataMappingFailed, FormMapping()),
            (Events.InvalidFormRequestBody, InvalidForm()),
        ];
    }

    [GeneratedRegex("""^Failed to read parameter "(?<type>.+) (?<name>[^ "]+)" from the request body as JSON\.$""")]
    private static partial Regex InvalidJson();

    [GeneratedRegex("""^Failed to bind parameter "(?<type>.+?) (?<name>[^ "]+)" from "(?<value>.*)"\.$""", RegexOptions.Singleline)]
    private static partial Regex BindingFailed();

    [GeneratedRegex("""^Required parameter "(?<type>.+) (?<name>[^ "]+)" was not provided from (?<source>.+)\.$""")]
    private static partial Regex Required();

    [GeneratedRegex("""^Implicit body inferred for parameter "(?<name>[^"]+)" but no body was provided\. Did you mean to use a Service instead\?$""")]
    private static partial Regex ImplicitBody();

    [GeneratedRegex("""^Expected a supported JSON media type but got "(?<contentType>.*)"\.$""")]
    private static partial Regex ContentType();

    [GeneratedRegex("""^Expected a supported form media type but got "(?<contentType>.*)"\.$""")]
    private static partial Regex FormContentType();

    [GeneratedRegex("""^Antiforgery validation failed when reading parameter "(?<type>.+) (?<name>[^ "]+)" from the request body as form\.$""")]
    private static partial Regex Antiforgery();

    [GeneratedRegex("""^Unexpected request without body, failed to bind parameter "(?<type>.+) (?<name>[^ "]+)" from the request body as form\.$""")]
    private static partial Regex WithoutBody();

    [GeneratedRegex("""^Failed to bind parameter "(?<type>.+) (?<name>[^ "]+)" from the request body as form\.$""")]
    private static partial Regex FormMapping();

    [GeneratedRegex("""^Failed to read parameter "(?<type>.+) (?<name>[^ "]+)" from the request body as form\.$""")]
    private static partial Regex InvalidForm();

    // Exceptions behind a 500.

    [GeneratedRegex("^Unable to resolve service for type '(?<service>[^']+)' while attempting to activate '(?<consumer>[^']+)'\\.$")]
    public static partial Regex ServiceNotRegisteredForConsumer();

    [GeneratedRegex("^No service for type '(?<service>[^']+)' has been registered\\.$")]
    public static partial Regex ServiceNotRegistered();

    [GeneratedRegex("^Cannot consume (?<lifetime>\\w+) service '(?<service>[^']+)' from (?<consumerLifetime>\\w+) '(?<consumer>[^']+)'\\.$")]
    public static partial Regex ScopedInSingleton();

    [GeneratedRegex("^Cannot resolve '[^']+' from root provider because it requires \\w+ service '(?<service>[^']+)'\\.$|^Cannot resolve \\w+ service '(?<service>[^']+)' from root provider\\.$")]
    public static partial Regex ScopedFromRoot();

    [GeneratedRegex("contains (?<kind>authorization|CORS|anti-forgery) metadata, but a middleware was not found")]
    public static partial Regex MiddlewareMissing();

    /// <summary>In the message when the metadata of the identity provider cannot be loaded.</summary>
    public const string IdentityProviderSettingsFailure = "IDX20803";

    /// <summary>
    /// JwtBearer swallows the failure above and validates without the provider's settings. What remains are the messages
    /// for "no issuer is configured" and "no keys were provided".
    /// </summary>
    public const string NoIssuerConfigured = "IDX10204";
    public const string NoKeysProvided = "IDX10500";

    public const string ObjectCycleMessage = "A possible object cycle was detected";
    public const string PostgresDateMessage = "Cannot write DateTime with Kind=";
    public const string DbContextInUseMessage = "A second operation was started on this context instance";
    public const string NoAuthenticationSchemeMessage = "No authenticationScheme was specified";
}
