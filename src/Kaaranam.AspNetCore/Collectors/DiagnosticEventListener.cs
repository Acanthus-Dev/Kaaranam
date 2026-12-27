using System.Collections.Concurrent;
using System.Reflection;
using Kaaranam.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using static Kaaranam.FrameworkContracts;

namespace Kaaranam.Collectors;

/// <summary>Listens to the framework's diagnostic events for exceptions, matched endpoints and Kestrel rejections.</summary>
internal sealed class DiagnosticEventListener(KaaranamRuntime runtime) : IObserver<KeyValuePair<string, object?>>
{
    private static readonly ConcurrentDictionary<(Type, string), PropertyInfo?> _properties = new();

    public static bool IsListenedTo(string name) => name is
        Diagnostics.EndpointMatched or Diagnostics.UnhandledException or
        Diagnostics.HandledException or Diagnostics.KestrelBadRequest;

    public void OnNext(KeyValuePair<string, object?> diagnosticEvent)
    {
        try
        {
            switch (diagnosticEvent.Key)
            {
                case Diagnostics.EndpointMatched when diagnosticEvent.Value is HttpContext context:
                    RequestState.From(context)?.EndpointMatched(context);
                    break;

                case Diagnostics.UnhandledException or Diagnostics.HandledException when diagnosticEvent.Value is { } payload:
                    if (Read(payload, "httpContext") is HttpContext failed && Read(payload, "exception") is Exception exception)
                    {
                        RequestState.From(failed)?.Record("exceptions", evidence => evidence.AddException(exception));
                    }

                    break;

                case Diagnostics.KestrelBadRequest when diagnosticEvent.Value is IFeatureCollection features:
                    // Kestrel raises this event for requests that reached the app too. The middleware explains those.
                    if (features.Get<RequestState>() is null && features.Get<IBadRequestExceptionFeature>()?.Error is { } error)
                    {
                        runtime.ServerRejected(error);
                    }

                    break;
            }
        }
        catch (Exception exception)
        {
            runtime.Errors.Report("diagnostic events", exception);
        }
    }

    public void OnCompleted()
    {
    }

    public void OnError(Exception error)
    {
    }

    /// <summary>The payloads are anonymous types.</summary>
    private static object? Read(object payload, string property) =>
        _properties.GetOrAdd((payload.GetType(), property), key => key.Item1.GetProperty(key.Item2))?.GetValue(payload);
}
