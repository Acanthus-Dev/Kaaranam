using System.Globalization;
using Kaaranam;
using Kaaranam.Collectors;
using Kaaranam.Hosting;
using Kaaranam.Output;
using Kaaranam.Rules;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Adds Kaaranam to an app.</summary>
public static class KaaranamServiceCollectionExtensions
{
    /// <summary>
    /// Explains why the app sent each error response. Call this after <c>AddAuthentication</c>, <c>AddAuthorization</c>,
    /// <c>AddCors</c> and <c>AddControllers</c>.
    /// </summary>
    /// <param name="services">The app's services.</param>
    /// <param name="configure">Changes the settings. This wins over the <c>Kaaranam</c> configuration section.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddKaaranam(this IServiceCollection services, Action<KaaranamOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        if (!services.Any(d => d.ServiceType == typeof(KaaranamHost)))
        {
            AddCore(services);
        }

        if (configure is not null)
        {
            services.Configure(configure);
        }

        // A second call can wrap services that were registered after the first one.
        ServiceDecorator.TryDecorate<IAuthenticationService, AuthenticationCollector>(services);
        ServiceDecorator.TryDecorate<IAuthorizationMiddlewareResultHandler, AuthorizationCollector>(services);
        ServiceDecorator.TryDecorate<ICorsService, CorsCollector>(services);
        return services;
    }

    /// <summary>Adds a rule of the app's own. The rule is a singleton.</summary>
    /// <typeparam name="TRule">The rule.</typeparam>
    /// <param name="services">The app's services.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddKaaranamRule<TRule>(this IServiceCollection services)
        where TRule : class, IResponseRule
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IResponseRule, TRule>());
        return services;
    }

    private static void AddCore(IServiceCollection services)
    {
        services.AddOptions();
        services.AddSingleton<KaaranamHost>();
        services.AddSingleton<IConfigureOptions<KaaranamOptions>, ConfigureFromEnvironment>();
        foreach (IResponseRule rule in BuiltInRules.Create())
        {
            services.AddSingleton(rule);
        }

        // The first startup filter is the outermost, so nothing in the app runs outside Kaaranam.
        services.Insert(0, ServiceDescriptor.Singleton<IStartupFilter, KaaranamStartupFilter>());

        services.AddSingleton<ILoggerProvider, EvidenceLoggerProvider>();
        services.Configure<LoggerFilterOptions>(EvidenceLoggerProvider.AddFilters);

        // Neither line adds MVC or the problem details service to an app that does not use them.
        services.Configure<MvcOptions>(options => options.Filters.Add(new MvcResultCollector()));
        services.PostConfigure<ProblemDetailsOptions>(ProblemDetailsCollector.Attach);
    }

    /// <summary>The environment's defaults, then the configuration section. Code passed to AddKaaranam comes later.</summary>
    private sealed class ConfigureFromEnvironment(IServiceProvider services) : IConfigureOptions<KaaranamOptions>
    {
        public void Configure(KaaranamOptions options)
        {
            options.IsDevelopment = services.GetService<IHostEnvironment>()?.IsDevelopment() ?? false;
            if (services.GetService<IConfiguration>()?.GetSection("Kaaranam") is not { } section)
            {
                return;
            }

            // Read by hand: the configuration binder would turn "not set" into an explicit value.
            Bool("Enabled", v => options.Enabled = v);
            Bool("Output:Log", v => options.Output.Log = v);
            Bool("Output:ResponseHeader", v => options.Output.ResponseHeader = v);
            Bool("Output:ResponseBody", v => options.Output.ResponseBody = v);
            Bool("Output:CodeSamples", v => options.Output.CodeSamples = v);
            Bool("Output:Hints", v => options.Output.Hints = v);
            Read("Output:RepeatWindow", (string s, out TimeSpan v) => TimeSpan.TryParse(s, CultureInfo.InvariantCulture, out v), v => options.Output.RepeatWindow = v);
            Read("Masking:Level", (string s, out MaskingLevel v) => Enum.TryParse(s, ignoreCase: true, out v) && Enum.IsDefined(v), v => options.Masking.Level = v);
            List("Masking:Fields", options.Masking.Fields);
            List("Masking:ClaimTypes", options.Masking.ClaimTypes);
            List("Masking:Patterns", options.Masking.Patterns);
            List("IgnoredPaths", options.IgnoredPaths);
            List("DisabledRules", options.DisabledRules);

            foreach (string value in Values("IgnoredStatusCodes"))
            {
                if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int code))
                {
                    options.IgnoredStatusCodes.Add(code);
                }
                else
                {
                    Problem("IgnoredStatusCodes");
                }
            }

            void Bool(string key, Action<bool> set) => Read(key, bool.TryParse, set);

            void Read<T>(string key, TryParse<T> parse, Action<T> set)
            {
                if (section[key] is not { Length: > 0 } text)
                {
                    return;
                }

                if (parse(text, out T value))
                {
                    set(value);
                }
                else
                {
                    Problem(key);
                }
            }

            void List(string key, IList<string> list)
            {
                foreach (string value in Values(key))
                {
                    list.Add(value);
                }
            }

            IEnumerable<string> Values(string key) => section.GetSection(key).GetChildren().Select(c => c.Value).OfType<string>();

            void Problem(string key) =>
                options.ConfigurationProblems.Add($"The configuration value 'Kaaranam:{key}' is not valid. It is ignored.");
        }

        private delegate bool TryParse<T>(string text, out T value);
    }
}
