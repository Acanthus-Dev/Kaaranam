using Kaaranam.Collectors;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Kaaranam.Hosting;

/// <summary>Warns once, at startup, about collectors that are not attached and settings that do not work.</summary>
internal static class StartupCheck
{
    public static void Run(IServiceProvider services, KaaranamRuntime runtime)
    {
        KaaranamOptions options = runtime.Options;
        var inactive = new List<string>();
        var fixes = new List<string>();

        using (IServiceScope scope = services.CreateScope())
        {
            Check<IAuthenticationService>("authentication", "AddAuthentication()");
            Check<IAuthorizationMiddlewareResultHandler>("authorization", "AddAuthorization()");
            Check<ICorsService>("CORS", "AddCors()");

            void Check<T>(string collector, string call)
                where T : class
            {
                try
                {
                    // An app that does not use the feature has no such service, and that is fine.
                    if (scope.ServiceProvider.GetService<T>() is { } service and not IEvidenceDecorator)
                    {
                        inactive.Add(collector);
                        fixes.Add(call);
                    }
                }
                catch (Exception exception)
                {
                    runtime.Errors.Report("startup check of " + collector, exception);
                }
            }
        }

        runtime.LogListenerIsActive = AttachLogListener(services, runtime);
        if (!runtime.LogListenerIsActive)
        {
            inactive.Add("framework logs");
            fixes.Add("ClearProviders() or any call that replaces the logger factory");
        }

        if (inactive.Count > 0)
        {
            runtime.Errors.Warn(
                $"These Kaaranam collectors are not active, so some responses cannot be explained: {string.Join(", ", inactive)}. " +
                $"Move AddKaaranam() below {string.Join(", ", fixes)} and below calls that use them, such as AddControllers().");
        }

        foreach (string problem in options.ConfigurationProblems.Concat(runtime.Engine.Problems)
            .Concat(runtime.Masker.Scrubber.InvalidPatterns.Select(_ => "Masking.Patterns contains an invalid regular expression. It is ignored.")))
        {
            runtime.Errors.Warn("Kaaranam: " + problem);
        }

        if (!options.IsDevelopment && (options.Output.ResponseHeader || options.Output.ResponseBody))
        {
            string where = options.Output switch
            {
                { ResponseHeader: true, ResponseBody: true } => "header and body",
                { ResponseHeader: true } => "header",
                _ => "body",
            };
            runtime.Errors.Warn($"Kaaranam explanations are visible to callers in the response {where}, outside Development.");
        }
    }

    /// <summary>A replaced logger factory never asks for our provider, and a removed provider is never asked.</summary>
    private static bool AttachLogListener(IServiceProvider services, KaaranamRuntime runtime)
    {
        if (services.GetServices<ILoggerProvider>().OfType<EvidenceLoggerProvider>().FirstOrDefault() is not { } provider)
        {
            return false;
        }

        provider.Runtime = runtime;
        ILogger logger = services.GetRequiredService<ILoggerFactory>()
            .CreateLogger(FrameworkContracts.Categories.RequestDelegateFactory);
        return provider.IsAttached && logger.IsEnabled(LogLevel.Debug);
    }
}
