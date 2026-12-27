using Kaaranam.Engine;
using Kaaranam.Evidence;
using Kaaranam.Masking;
using Kaaranam.Output;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Kaaranam.Hosting;

/// <summary>Everything that lives as long as the app. Created once, by the startup filter.</summary>
internal sealed class KaaranamRuntime
{
    public const string LogCategory = "Kaaranam";

    private readonly LogWriter _log;

    public KaaranamRuntime(IServiceProvider services, InternalErrors errors, ILogger logger)
    {
        Errors = errors;
        Options = services.GetRequiredService<IOptions<KaaranamOptions>>().Value;
        Masker = new Masker(Options.Masking);
        Engine = new ExplanationEngine(LoadRules(services), Options, Errors);
        Routes = new RouteTable(services);
        IgnoredStatusCodes = [.. Options.IgnoredStatusCodes];
        IgnoredPaths =
        [
            .. Options.IgnoredPaths.Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => new PathString("/" + p.Trim().Trim('/'))),
        ];
        _log = new LogWriter(
            logger, Masker, Options.Output, new RepeatSuppressor(Options.Output.RepeatWindow, TimeProvider.System));
    }

    public KaaranamOptions Options { get; }

    public InternalErrors Errors { get; }

    public Masker Masker { get; }

    public ExplanationEngine Engine { get; }

    public RouteTable Routes { get; }

    public HashSet<int> IgnoredStatusCodes { get; }

    public PathString[] IgnoredPaths { get; }

    /// <summary>
    /// When false, the log listener gets no events. Whether an endpoint ran must then be assumed from the match alone.
    /// </summary>
    public bool LogListenerIsActive { get; set; }

    public void WriteLog(ExplanationResult result, string? traceId)
    {
        if (Options.Output.Log)
        {
            _log.Write(result, traceId);
        }
    }

    /// <summary>Explains a request that Kestrel refused before the app saw it.</summary>
    public void ServerRejected(Exception error)
    {
        try
        {
            // Kestrel logs this event for requests that reached the app too. The middleware explains those.
            string trace = error.StackTrace ?? "";
            if (!trace.Contains(nameof(KaaranamMiddleware), StringComparison.Ordinal) &&
                !trace.Contains(FrameworkContracts.StackFrames.KestrelBodyDrain, StringComparison.Ordinal))
            {
                ExplainRejection(error);
            }
        }
        catch (Exception exception)
        {
            Errors.Report("server rejections", exception);
        }
    }

    private void ExplainRejection(Exception error)
    {
        int status = (error as BadHttpRequestException)?.StatusCode ?? 400;
        if (!Options.Enabled || IgnoredStatusCodes.Contains(status))
        {
            return;
        }

        var evidence = new ResponseEvidence { StatusCode = status, Exception = error, RejectedByServer = true };
        if (Engine.Explain(evidence) is { } result)
        {
            WriteLog(result, traceId: null);
        }
    }

    private IEnumerable<IResponseRule> LoadRules(IServiceProvider services)
    {
        try
        {
            return services.GetServices<IResponseRule>().ToArray();
        }
        catch (Exception exception)
        {
            // A custom rule that cannot be created must not stop the app or the other rules.
            Errors.Report("custom rules", exception);
            return Rules.BuiltInRules.Create();
        }
    }
}
