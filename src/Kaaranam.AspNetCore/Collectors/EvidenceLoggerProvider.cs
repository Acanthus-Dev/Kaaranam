using Kaaranam.Evidence;
using Kaaranam.Hosting;
using Microsoft.Extensions.Logging;
using static Kaaranam.FrameworkContracts;

namespace Kaaranam.Collectors;

/// <summary>
/// Listens to selected framework events. Filter rules for this provider alone let the events through at Debug,
/// so the app's own providers do not become noisier.
/// </summary>
internal sealed class EvidenceLoggerProvider : ILoggerProvider
{
    private static readonly Dictionary<string, (LogLevel Level, string[] Events)> _listened = new(StringComparer.Ordinal)
    {
        [Categories.RequestDelegateFactory] = (LogLevel.Debug, BindingEvents),
        [Categories.RequestDelegateGenerator] = (LogLevel.Debug, BindingEvents),
        [Categories.ObjectResultExecutor] = (LogLevel.Warning, [Events.NoFormatter]),
        // For the developer page this event is the only sign of the exception before the page is written.
        [Categories.DeveloperExceptionPage] = (LogLevel.Error, [Events.UnhandledException]),
        [Categories.SystemTextJsonInputFormatter] = (LogLevel.Debug, [Events.SystemTextJsonInputException]),
        [Categories.RateLimiting] = (LogLevel.Debug, [Events.RequestRejectedLimitsExceeded]),
        [Categories.Cors] = (LogLevel.Information, [Events.NoCorsPolicyFound]),
        [Categories.HostFiltering] = (LogLevel.Information, [Events.NoAllowedHostMatched, Events.RequestRejectedMissingHost]),
        [Categories.EndpointMiddleware] = (LogLevel.Information, [Events.ExecutingEndpoint]),
        [Categories.EndpointRoutingMiddleware] = (LogLevel.Information, [Events.ExecutingEndpoint]),
        [Categories.RequestTimeouts] = (LogLevel.Warning, [Events.TimeoutExceptionHandled]),
        [Categories.ExceptionHandler] = (LogLevel.Debug, [Events.RequestAborted]),
        [Categories.KestrelBadRequests] = (LogLevel.Debug, [Events.ConnectionBadRequest]),
    };

    private static string[] BindingEvents =>
    [
        Events.RequestBodyIOException, Events.InvalidJsonRequestBody, Events.ParameterBindingFailed,
        Events.RequiredParameterNotProvided, Events.ImplicitBodyNotProvided, Events.UnexpectedContentType,
        Events.UnexpectedNonFormContentType, Events.InvalidFormRequestBody, Events.InvalidAntiforgeryToken,
        Events.FormDataMappingFailed, Events.UnexpectedRequestWithoutBody,
    ];

    /// <summary>Whether the app's logger factory has asked this provider for a listened category.</summary>
    public bool IsAttached { get; private set; }

    /// <summary>Set at startup. Receives requests that the server rejected, which have no request state.</summary>
    public KaaranamRuntime? Runtime { get; set; }

    public static void AddFilters(LoggerFilterOptions options)
    {
        string provider = typeof(EvidenceLoggerProvider).FullName!;
        options.Rules.Add(new LoggerFilterRule(provider, null, LogLevel.None, null));
        foreach ((string category, (LogLevel level, _)) in _listened)
        {
            options.Rules.Add(new LoggerFilterRule(provider, category, level, null));
        }
    }

    public ILogger CreateLogger(string categoryName)
    {
        if (!_listened.TryGetValue(categoryName, out var listened))
        {
            return Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;
        }

        IsAttached = true;
        return new Listener(this, listened.Level, listened.Events);
    }

    public void Dispose()
    {
    }

    private sealed class Listener(EvidenceLoggerProvider provider, LogLevel minimum, string[] events) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= minimum && logLevel != LogLevel.None;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (eventId.Name is not { } name || !events.Contains(name))
            {
                return;
            }

            if (name == Events.ConnectionBadRequest)
            {
                if (exception is not null)
                {
                    provider.Runtime?.ServerRejected(exception);
                }

                return;
            }

            if (RequestState.Current is not { } request)
            {
                return;
            }

            if (name == Events.ExecutingEndpoint)
            {
                request.EndpointExecuting();
                return;
            }

            var values = state as IReadOnlyList<KeyValuePair<string, object?>>;
            request.Record("log listener", evidence => Add(evidence, name, values, exception));
        }

        private static void Add(
            RequestEvidence evidence, string name, IReadOnlyList<KeyValuePair<string, object?>>? values, Exception? exception)
        {
            switch (name)
            {
                case Events.UnhandledException when exception is not null:
                    evidence.AddException(exception);
                    break;
                case Events.UnhandledException:
                    break;
                case Events.NoFormatter:
                    evidence.SetNoFormatter();
                    break;
                case Events.SystemTextJsonInputException:
                    evidence.SetInvalidMvcJson();
                    break;
                case Events.RequestRejectedLimitsExceeded:
                    evidence.SetRateLimited();
                    break;
                case Events.TimeoutExceptionHandled:
                    evidence.SetTimedOut();
                    break;
                case Events.RequestAborted:
                    evidence.SetHandledAsAborted();
                    break;
                case Events.NoCorsPolicyFound:
                    evidence.SetNoCorsPolicy();
                    break;
                case Events.NoAllowedHostMatched:
                    evidence.SetHostRejected(Value("Host"));
                    break;
                case Events.RequestRejectedMissingHost:
                    evidence.SetHostRejected(null);
                    break;
                case Events.RequestBodyIOException when exception is not null:
                    evidence.AddBodyReadFailure(exception);
                    break;
                case Events.RequestBodyIOException:
                    break;
                default:
                    evidence.AddBinding(new BindingFact(name)
                    {
                        ParameterType = Value("ParameterType"),
                        ParameterName = Value("ParameterName"),
                        Value = Value("SourceValue"),
                        Source = Value("Source"),
                        ContentType = Value("ContentType"),
                        JsonPath = (exception as System.Text.Json.JsonException)?.Path,
                    });
                    break;
            }

            string? Value(string key) => values?.FirstOrDefault(v => v.Key == key).Value?.ToString();
        }
    }
}
