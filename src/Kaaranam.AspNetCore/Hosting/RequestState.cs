using System.Reflection;
using Kaaranam.Engine;
using Kaaranam.Evidence;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Validation;

namespace Kaaranam.Hosting;

/// <summary>
/// Kaaranam's state for one request. It lives in <see cref="HttpContext.Features"/>, and in an async local so that
/// the log listener can find it. <see cref="Complete"/> drops everything when the request ends.
/// </summary>
internal sealed class RequestState(KaaranamRuntime runtime, HttpContext context)
{
    private static readonly AsyncLocal<RequestState?> _current = new();

    private readonly Lock _lock = new();
    private volatile HttpContext? _context = context;
    private RequestEvidence? _evidence;
    private Endpoint? _endpoint;
    private volatile bool _endpointRan;
    private volatile bool _endpointCaptured;

    private ExplanationResult? _cached;
    private (int Version, int Status, bool Ran) _cachedFor = (-1, 0, false);

    public static RequestState? Current
    {
        get => _current.Value;
        set => _current.Value = value;
    }

    public KaaranamRuntime Runtime { get; } = runtime;

    /// <summary>The path before the app could rewrite it.</summary>
    public string Path { get; } = context.Request.Path.Value ?? "";

    public bool HasEvidence => _evidence is not null;

    public static RequestState? From(HttpContext context) => context.Features.Get<RequestState>();

    /// <summary>Adds evidence. A failure here is reported and never reaches the app.</summary>
    public void Record(string collector, Action<RequestEvidence> add)
    {
        try
        {
            RequestEvidence evidence;
            lock (_lock)
            {
                if (_context is null)
                {
                    return; // Work that outlives the request.
                }

                evidence = _evidence ??= new RequestEvidence();
                CaptureEndpoint(_context);
            }

            add(evidence);
        }
        catch (Exception exception)
        {
            Runtime.Errors.Report(collector, exception);
        }
    }

    public void EndpointExecuting()
    {
        if (_context is { } context)
        {
            CaptureEndpoint(context);
            if (!FindOriginalEndpoint(context, out _))
            {
                _endpointRan = true;
            }
        }
    }

    /// <summary>Explains the response, or returns null if there is nothing to say.</summary>
    /// <param name="statusCode">The status that is about to be sent.</param>
    public ExplanationResult? Explain(int statusCode)
    {
        if (_context is not { } context || Runtime.IgnoredStatusCodes.Contains(statusCode))
        {
            return null;
        }

        // The normal case for a successful response: nothing to do.
        bool escaped = _evidence is { ExceptionEscaped: true };
        if (statusCode < 400 && !escaped && !Runtime.Options.Output.Hints &&
            _evidence is not { Cors: not null } and not { NoCorsPolicy: true })
        {
            return null;
        }

        var key = (_evidence?.Version ?? 0, statusCode, _endpointRan);
        if (_cachedFor != key)
        {
            _cached = Runtime.Engine.Explain(CreateSnapshot(context, statusCode));
            _cachedFor = key;
        }

        return _cached;
    }

    /// <summary>Adds the header just before the response starts.</summary>
    public void WriteHeader()
    {
        if (_context is { } context)
        {
            Output.HeaderWriter.Write(context, Explain(context.Response.StatusCode));
        }
    }

    /// <summary>Forgets everything about the request.</summary>
    public void Complete()
    {
        lock (_lock)
        {
            _context = null;
            _evidence = null;
            _endpoint = null;
            _cached = null;
        }
    }

    /// <summary>
    /// Error pages run the pipeline a second time. The endpoint of the first run is the one that matters, so it is
    /// kept as soon as it is known.
    /// </summary>
    private void CaptureEndpoint(HttpContext context)
    {
        if (_endpointCaptured)
        {
            return;
        }

        bool reran = FindOriginalEndpoint(context, out Endpoint? endpoint);
        endpoint ??= reran ? null : context.GetEndpoint();
        if (reran || endpoint is not null)
        {
            _endpoint = endpoint;
            _endpointCaptured = true;
        }
    }

    private static bool FindOriginalEndpoint(HttpContext context, out Endpoint? endpoint)
    {
        if (context.Features.Get<IExceptionHandlerFeature>() is { } handler)
        {
            endpoint = handler.Endpoint;
            return true;
        }

        if (context.Features.Get<IStatusCodeReExecuteFeature>() is { } reExecute)
        {
            endpoint = reExecute.Endpoint;
            return true;
        }

        endpoint = null;
        return false;
    }

    private ResponseEvidence CreateSnapshot(HttpContext context, int statusCode)
    {
        HttpRequest request = context.Request;
        IExceptionHandlerFeature? handler = context.Features.Get<IExceptionHandlerFeature>();
        RequestEvidence? evidence = _evidence;

        CaptureEndpoint(context);
        Endpoint? endpoint = _endpoint;

        bool replaced = FrameworkContracts.BuiltInEndpoints.ReplacesAppEndpoint(endpoint?.DisplayName);
        bool refused = evidence?.Authorization is not null;
        var antiforgery = context.Features.Get<IAntiforgeryValidationFeature>();
        string? origin = Text(request.Headers.Origin);
        Exception? exception = evidence?.Exception ?? handler?.Error;
        BadHttpRequestException? bodyFailure = evidence?.BodyReadFailure as BadHttpRequestException;

        return new ResponseEvidence
        {
            StatusCode = statusCode,
            Method = request.Method,
            Path = Path,
            RoutePattern = replaced ? null : (endpoint as RouteEndpoint)?.RoutePattern.RawText,
            EndpointName = replaced ? null : CleanName(endpoint),
            MatchedEndpoint = endpoint?.DisplayName,
            EndpointRan = endpoint is not null && !replaced && !refused && (_endpointRan || !Runtime.LogListenerIsActive),
            Exception = exception ?? bodyFailure,
            ExceptionEscaped = evidence is { ExceptionEscaped: true },
            Authentication = evidence?.Authentication ?? [],
            AuthenticationChallenged = evidence is { AuthenticationChallenged: true },
            DefaultScheme = evidence?.DefaultScheme,
            Authorization = evidence?.Authorization,
            Origin = origin,
            Cors = evidence?.Cors,
            NoCorsPolicy = evidence is { NoCorsPolicy: true },
            Binding = evidence?.Binding ??
                (exception is BadHttpRequestException badRequest ? BindingFact.FromException(badRequest) : null),
            Mvc = evidence?.Mvc,
            ValidationErrors = evidence?.ValidationErrors,
            InvalidMvcJson = evidence is { InvalidMvcJson: true },
            NoFormatter = evidence is { NoFormatter: true },
            RateLimited = evidence is { RateLimited: true },
            TimedOut = evidence is { TimedOut: true },
            WronglyAborted = statusCode == StatusCodes.Status499ClientClosedRequest &&
                evidence is { HandledAsAborted: true } && !context.RequestAborted.IsCancellationRequested,
            HostRejected = evidence is { HostRejected: true },
            RejectedHost = evidence?.RejectedHost,
            HasAuthorizationHeader = request.Headers.Authorization.Count > 0,
            IsPreflight = HttpMethods.IsOptions(request.Method) && origin is not null &&
                request.Headers.AccessControlRequestMethod.Count > 0,
            IsWebSocketRequest = string.Equals(request.Headers.Upgrade, "websocket", StringComparison.OrdinalIgnoreCase),
            IsHttps = request.IsHttps,
            IsSameOrigin = origin is not null && IsSameOrigin(request, origin),
            Accept = Text(request.Headers.Accept),
            ContentType = request.ContentType,
            HasMinimalValidation = statusCode == 400 && HasMinimalValidation(context, endpoint),
            AllowedMethods = Text(context.Response.Headers.Allow),
            AntiforgeryInvalid = antiforgery is { IsValid: false },
            AntiforgeryError = antiforgery?.Error,
            Routes = new RouteLookup(Runtime.Routes, context, Path),
        };
    }

    private static bool HasMinimalValidation(HttpContext context, Endpoint? endpoint)
    {
#pragma warning disable ASP0029 // Marked experimental in .NET 10.
        return endpoint?.Metadata.GetMetadata<MethodInfo>() is { } handler &&
            context.RequestServices.GetService<IOptions<ValidationOptions>>()?.Value is { Resolvers.Count: > 0 } options &&
            handler.GetParameters().Any(p => options.TryGetValidatableParameterInfo(p, out _));
#pragma warning restore ASP0029
    }

    private static string? Text(Microsoft.Extensions.Primitives.StringValues values) =>
        values.Count == 0 ? null : values.ToString();

    /// <summary>
    /// Browsers also send Origin on same-origin POST requests, where CORS does not matter. Only the host is compared,
    /// because a proxy may have ended HTTPS before the request reached the app.
    /// </summary>
    private static bool IsSameOrigin(HttpRequest request, string origin)
    {
        if (request.Headers["Sec-Fetch-Site"] == "same-origin")
        {
            return true;
        }

        int separator = origin.IndexOf("://", StringComparison.Ordinal);
        return separator > 0 && request.Host.HasValue &&
            origin.AsSpan(separator + 3).Equals(request.Host.Value, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>"HTTP: GET /orders" becomes "GET /orders", and the assembly after a controller action is dropped.</summary>
    private static string? CleanName(Endpoint? endpoint)
    {
        if (endpoint is null)
        {
            return null;
        }

        string name = endpoint.DisplayName ?? (endpoint as RouteEndpoint)?.RoutePattern.RawText ?? "the endpoint";
        if (name.StartsWith("HTTP: ", StringComparison.Ordinal))
        {
            return name["HTTP: ".Length..];
        }

        int assembly = name.LastIndexOf(" (", StringComparison.Ordinal);
        return assembly > 0 && name.EndsWith(')') ? name[..assembly] : name;
    }
}
