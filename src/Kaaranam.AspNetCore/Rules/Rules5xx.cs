using System.Data.Common;
using System.Diagnostics;
using System.Net.Sockets;
using System.Reflection;
using System.Text.RegularExpressions;
using Kaaranam.Engine;
using Kaaranam.Masking;
using static Kaaranam.Masking.MaskedText;
using static Kaaranam.Masking.MaskedValue;

namespace Kaaranam.Rules;

internal sealed class RateLimitRule() : BuiltInRule("K503.1", Producer.Limit)
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        if (!evidence.RateLimited)
        {
            return null;
        }

        return evidence.StatusCode == 503
            ? Explanation.Create(
                Confidence.Certain, "The app's rate limit was reached. This is not an outage",
                "Wait and retry, or raise the limit. Set RejectionStatusCode to 429, so that callers know it too",
                """
                builder.Services.AddRateLimiter(o =>
                    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests);
                """)
            : Explanation.Create(
                Confidence.Certain, "The app's rate limit was reached. This is not an outage", "Wait and retry, or raise the limit");
    }
}

internal sealed class HealthCheckRule() : BuiltInRule("K503.2", Producer.App)
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        evidence is { StatusCode: 503, MatchedEndpoint: FrameworkContracts.BuiltInEndpoints.HealthChecks }
            ? Explanation.Create(Confidence.Likely, "A health check reported Unhealthy", "Look at the health check results")
            : null;
}

internal sealed class RequestTimeoutRule() : BuiltInRule("K504.1", Producer.Timeout)
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        if (!evidence.TimedOut && !evidence.WronglyAborted)
        {
            return null;
        }

        MaskedText why = Of(
            "The app's own request timeout stopped {0} before it was finished", Name(evidence.EndpointName ?? "the request"));
        return evidence.TimedOut
            ? Explanation.Create(
                Confidence.Certain, why,
                "Find out what is slow there. If it needs longer, give this endpoint more time with WithRequestTimeout or [RequestTimeout]")
            : Explanation.Create(
                Confidence.Likely, why,
                "Call UseExceptionHandler() before UseRequestTimeouts(). Otherwise the timeout is reported as if the caller had left");
    }
}

/// <summary>Looks through wrapped exceptions for the cause.</summary>
internal static class ExceptionChain
{
    private const int MaxExceptions = 20;

    public static IEnumerable<Exception> All(Exception? exception)
    {
        var pending = new Queue<Exception?>([exception]);
        for (int seen = 0; pending.Count > 0 && seen < MaxExceptions; seen++)
        {
            if (pending.Dequeue() is not { } current)
            {
                continue;
            }

            yield return current;
            if (current is AggregateException aggregate)
            {
                foreach (Exception inner in aggregate.InnerExceptions)
                {
                    pending.Enqueue(inner);
                }
            }
            else
            {
                pending.Enqueue(current.InnerException);
            }
        }
    }

    public static Exception Root(Exception exception) => exception switch
    {
        AggregateException { InnerExceptions: [var first, ..] } => Root(first),
        { InnerException: { } inner } => Root(inner),
        _ => exception,
    };

    public static bool Has<T>(Exception? exception, string text)
        where T : Exception =>
        All(exception).Any(e => e is T && e.Message.Contains(text, StringComparison.Ordinal));

    public static Match? Find<T>(Exception? exception, params Regex[] patterns)
        where T : Exception =>
        All(exception).OfType<T>().SelectMany(e => patterns.Select(p => p.Match(e.Message))).FirstOrDefault(m => m.Success);

    /// <summary>
    /// The first frame of the app's own code, such as "OrderService.Load (OrderService.cs:42)".
    /// Frames with a source file come first, because libraries rarely ship them.
    /// </summary>
    public static string? AppFrame(Exception exception)
    {
        string? first = null;
        foreach (StackFrame frame in new StackTrace(exception, fNeedFileInfo: true).GetFrames())
        {
            if (frame.GetMethod() is not { DeclaringType: { } type } method || IsFramework(type.Assembly) ||
                type.Namespace == FrameworkContracts.GeneratedEndpointNamespace)
            {
                continue;
            }

            string name = MethodName(type, method);
            if (frame.GetFileName() is { } file && frame.GetFileLineNumber() is > 0 and var line)
            {
                return $"{name} ({file[(file.LastIndexOfAny(['/', '\\']) + 1)..]}:{line})";
            }

            first ??= name;
        }

        return first;
    }

    private static bool IsFramework(Assembly assembly) =>
        assembly == typeof(ExceptionChain).Assembly ||
        assembly.GetName().Name is not { } name ||
        name is "System" or "mscorlib" or "netstandard" ||
        name.StartsWith("System.", StringComparison.Ordinal) ||
        name.StartsWith("Microsoft.", StringComparison.Ordinal);

    /// <summary>Undoes the names that the compiler gives to async methods and lambdas.</summary>
    private static string MethodName(Type type, MethodBase method)
    {
        string name = method.Name;
        while (type.Name.StartsWith('<') && type.DeclaringType is { } outer)
        {
            if (Between(type.Name) is { Length: > 0 } original)
            {
                name = original;
            }

            type = outer;
        }

        if (name.StartsWith('<'))
        {
            name = Between(name) is { Length: > 0 } original ? original.TrimStart('<').TrimEnd('$', '>') : "a lambda";
        }

        return $"{type.Name}.{name}";

        static string? Between(string text) => text.LastIndexOf('>') is > 0 and var end ? text[1..end] : null;
    }
}

internal abstract class ExceptionRule(string id, RuleKind kind = RuleKind.Main) : BuiltInRule(id, Producer.Exception, kind);

internal sealed class ServiceNotRegisteredRule() : ExceptionRule("K500.1")
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        if (ExceptionChain.Find<InvalidOperationException>(
            evidence.Exception, FrameworkContracts.ServiceNotRegisteredForConsumer(), FrameworkContracts.ServiceNotRegistered()) is not { } match)
        {
            return null;
        }

        MaskedValue service = Name(RuleText.ShortType(match.Groups["service"].Value));
        string consumer = match.Groups["consumer"].Success
            ? RuleText.ShortType(match.Groups["consumer"].Value)
            : evidence.EndpointName ?? "the app";
        return Explanation.Create(
            Confidence.Certain,
            Of("{0} is not registered; it is needed by {1}", service, Name(consumer)),
            Of("builder.Services.AddScoped<{0}, …>()", service),
            "builder.Services.AddScoped<IService, Service>();");
    }
}

internal sealed class ScopedServiceRule() : ExceptionRule("K500.2")
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        ExceptionChain.Find<InvalidOperationException>(
            evidence.Exception, FrameworkContracts.ScopedInSingleton(), FrameworkContracts.ScopedFromRoot()) is { } match
            ? Explanation.Create(
                Confidence.Certain,
                Of("Scoped service {0} is used where only a singleton can live", Name(RuleText.ShortType(match.Groups["service"].Value))),
                "Use IServiceScopeFactory, or change the lifetime",
                """
                using var scope = scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<IService>();
                """)
            : null;
}

internal sealed class ObjectCycleRule() : ExceptionRule("K500.3")
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        ExceptionChain.Has<System.Text.Json.JsonException>(evidence.Exception, FrameworkContracts.ObjectCycleMessage)
            ? Explanation.Create(
                Confidence.Certain,
                "The returned object refers back to itself",
                "Return a DTO, or set ReferenceHandler.IgnoreCycles",
                """
                builder.Services.ConfigureHttpJsonOptions(o =>
                    o.SerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles);
                """)
            : null;
}

internal sealed class PostgresDateRule() : ExceptionRule("K500.4")
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        ExceptionChain.Has<Exception>(evidence.Exception, FrameworkContracts.PostgresDateMessage)
            ? Explanation.Create(
                Confidence.Certain,
                "PostgreSQL timestamptz accepts only UTC dates",
                "Use DateTime.UtcNow, or convert with ToUniversalTime()",
                "order.CreatedAt = DateTime.UtcNow;")
            : null;
}

internal sealed class DbContextInUseRule() : ExceptionRule("K500.5")
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        ExceptionChain.Has<InvalidOperationException>(evidence.Exception, FrameworkContracts.DbContextInUseMessage)
            ? Explanation.Create(
                Confidence.Certain,
                "Two operations ran on the same DbContext together",
                "Await each call, or use IDbContextFactory",
                """
                var orders = await db.Orders.ToListAsync();
                var users = await db.Users.ToListAsync();
                """)
            : null;
}

internal sealed class DatabaseRule() : ExceptionRule("K500.6")
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        // A failed connection is a DbException around a socket error or a timeout, which is then the root.
        DbException? failure = ExceptionChain.All(evidence.Exception).OfType<DbException>().LastOrDefault();
        if (failure is null ||
            ExceptionChain.Root(failure) is not (DbException or TimeoutException or SocketException or IOException) ||
            ExceptionChain.Has<Exception>(evidence.Exception, FrameworkContracts.PostgresDateMessage))
        {
            return null;
        }

        return Explanation.Create(
            Confidence.Likely,
            Of("The database call failed: {0}", Message(failure)),
            "Check the server, the connection and the query");
    }
}

internal sealed class MiddlewareMissingRule() : ExceptionRule("K500.7")
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        if (ExceptionChain.Find<InvalidOperationException>(evidence.Exception, FrameworkContracts.MiddlewareMissing()) is not { } match)
        {
            return null;
        }

        string call = match.Groups["kind"].Value switch
        {
            "authorization" => "UseAuthorization()",
            "CORS" => "UseCors()",
            _ => "UseAntiforgery()",
        };
        return Explanation.Create(
            Confidence.Certain,
            Of("{0} needs {1}, which is not in the pipeline", Name(evidence.EndpointName ?? "The endpoint"), Name(call)),
            "Add that line, between routing and endpoints",
            $"""
            app.UseRouting();
            app.{call};
            """);
    }
}

internal sealed class NoDefaultSchemeRule() : ExceptionRule("K500.8")
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        ExceptionChain.Has<InvalidOperationException>(evidence.Exception, FrameworkContracts.NoAuthenticationSchemeMessage)
            ? Explanation.Create(
                Confidence.Certain,
                "No default authentication scheme is set",
                "Name it in AddAuthentication(\"<scheme>\")",
                """builder.Services.AddAuthentication("<scheme>");""")
            : null;
}

internal sealed class AmbiguousRouteRule() : ExceptionRule("K500.9")
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        Exception? ambiguous = ExceptionChain.All(evidence.Exception)
            .FirstOrDefault(e => e.GetType().FullName == FrameworkContracts.AmbiguousMatchExceptionName);
        if (ambiguous is null)
        {
            return null;
        }

        // The message lists one endpoint on each line after the first.
        string routes = string.Join(", ", ambiguous.Message.Split('\n').Skip(1)
            .Select(l => l.Trim().Replace("HTTP: ", "", StringComparison.Ordinal)).Where(l => l.Length > 0));
        return Explanation.Create(
            Confidence.Certain,
            routes.Length == 0 ? "More than one route matches" : Of("More than one route matches: {0}", Name(routes)),
            "Change one route or its method");
    }
}

internal sealed class NullValueRule() : ExceptionRule("K500.10")
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        if (evidence.Exception is null)
        {
            return null;
        }

        Exception root = ExceptionChain.Root(evidence.Exception);
        if (root is not (NullReferenceException or ArgumentNullException))
        {
            return null;
        }

        return ExceptionChain.AppFrame(root) is { } frame
            ? Explanation.Create(Confidence.Likely, Of("A null value was used in {0}", Name(frame)), "Check that line")
            : Explanation.Create(Confidence.Likely, "A null value was used", "Look at the exception's stack trace");
    }
}

internal sealed class BadRequestAs500Rule() : ExceptionRule("K500.11", RuleKind.LinkedOnly)
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        evidence is { StatusCode: 500, BadRequest: { StatusCode: >= 400 and < 500 } badRequest }
            ? Explanation.Create(
                Confidence.Certain,
                Of("This is a client error ({0}), reported as 500 by the .NET 10 exception handler", Name(badRequest.StatusCode)),
                "Set ExceptionHandlerOptions.StatusCodeSelector",
                """
                app.UseExceptionHandler(new ExceptionHandlerOptions
                {
                    StatusCodeSelector = e => e is BadHttpRequestException b ? b.StatusCode : 500,
                });
                """)
            : null;
}

internal sealed class OtherExceptionRule() : ExceptionRule("K500.99", RuleKind.Fallback)
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        if (evidence.Exception is null)
        {
            return null;
        }

        Exception root = ExceptionChain.Root(evidence.Exception);
        MaskedValue type = Name(root.GetType().Name);
        return Explanation.Create(
            Confidence.Certain,
            Of("{0}: {1}", type, Message(root.Message.TrimEnd('.'))).IfHidden(Of("{0} was thrown", type)),
            ExceptionChain.AppFrame(root) is { } frame
                ? Of("Look at {0}", Name(frame))
                : "Look at the exception's stack trace in the log");
    }
}

internal sealed class EndpointReturnedOtherRule() : BuiltInRule("KAPP.1", Producer.App, RuleKind.Fallback)
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        evidence is { StatusCode: >= 400 and not (400 or 401 or 403 or 404), EndpointRan: true }
            ? Explanation.Create(
                Confidence.Certain,
                Of("{0} returned {1} itself", Name(evidence.EndpointName), Name(evidence.StatusCode)),
                "Look in that handler")
            : null;
}
