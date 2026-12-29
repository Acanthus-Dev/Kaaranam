using System.Collections.Immutable;
using Kaaranam.Evidence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.AspNetCore.Routing.Template;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;

namespace Kaaranam.Hosting;

/// <summary>The app's routes, prepared once and refreshed when the app's endpoints change.</summary>
internal sealed class RouteTable(IServiceProvider services)
{
    private readonly Lock _lock = new();
    private IChangeToken? _changeToken;
    private ImmutableArray<Entry> _entries = [];

    public ParameterPolicyFactory? PolicyFactory { get; } = services.GetService<ParameterPolicyFactory>();

    public ImmutableArray<Entry> Entries
    {
        get
        {
            lock (_lock)
            {
                if (_changeToken is null or { HasChanged: true } && services.GetService<EndpointDataSource>() is { } source)
                {
                    _changeToken = source.GetChangeToken();
                    _entries =
                    [
                        .. source.Endpoints.OfType<RouteEndpoint>()
                            .Where(e => e.RoutePattern.RawText is not null &&
                                e.Metadata.GetMetadata<ISuppressMatchingMetadata>() is not { SuppressMatching: true })
                            .Select(e => new Entry(e)),
                    ];
                }

                return _entries;
            }
        }
    }

    internal sealed class Entry
    {
        public Entry(RouteEndpoint endpoint)
        {
            Pattern = endpoint.RoutePattern;
            Text = "/" + endpoint.RoutePattern.RawText!.TrimStart('~', '/');
            Methods = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [];
            ContentTypes = endpoint.Metadata.GetMetadata<IAcceptsMetadata>()?.ContentTypes ??
                endpoint.Metadata.GetMetadata<ConsumesAttribute>()?.ContentTypes.ToArray() ?? [];
            Matcher = new TemplateMatcher(new RouteTemplate(endpoint.RoutePattern), new RouteValueDictionary(endpoint.RoutePattern.Defaults));
        }

        public RoutePattern Pattern { get; }

        public string Text { get; }

        public IReadOnlyList<string> Methods { get; }

        public IReadOnlyList<string> ContentTypes { get; }

        public TemplateMatcher Matcher { get; }

        public bool Accepts(string method) =>
            Methods.Count == 0 || Methods.Contains(method, StringComparer.OrdinalIgnoreCase);
    }
}

/// <summary>Looks up the path of one request in the route table.</summary>
internal sealed class RouteLookup(RouteTable table, HttpContext context, string path) : IRouteLookup
{
    private const int MaxPathLength = 256;
    private const int MaxSuggestions = 3;

    public ConstraintMiss? FindConstraintMiss()
    {
        if (table.PolicyFactory is null)
        {
            return null;
        }

        foreach (RouteTable.Entry entry in table.Entries)
        {
            var values = new RouteValueDictionary();
            if (!entry.Accepts(context.Request.Method) || !entry.Matcher.TryMatch(path, values))
            {
                continue;
            }

            foreach ((string name, IReadOnlyList<RoutePatternParameterPolicyReference> policies) in entry.Pattern.ParameterPolicies)
            {
                // An optional parameter that is absent is not checked.
                if (!values.TryGetValue(name, out object? value) || value is null)
                {
                    continue;
                }

                foreach (RoutePatternParameterPolicyReference policy in policies)
                {
                    // "nonfile" and "file" only sort requests between routes. They say nothing about a wrong value.
                    if (policy.Content is "nonfile" or "file" ||
                        table.PolicyFactory.Create(entry.Pattern.GetParameter(name), policy) is not IRouteConstraint constraint ||
                        constraint.Match(context, null, name, values, RouteDirection.IncomingRequest))
                    {
                        continue;
                    }

                    return new ConstraintMiss(
                        entry.Text, Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "",
                        policy.Content ?? constraint.GetType().Name, name);
                }
            }
        }

        return null;
    }

    public CloseRoutes FindCloseRoutes()
    {
        if (path.Length > MaxPathLength)
        {
            return new CloseRoutes([], false);
        }

        string[] segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        (string Text, bool Accepts)[] routes =
        [
            .. table.Entries
                .Select(e => (e.Text, e.Methods, Accepts: e.Accepts(context.Request.Method), Distance: Distance(e.Pattern, segments)))
                .Where(r => r.Distance is not null)
                .OrderBy(r => r.Distance).ThenByDescending(r => r.Accepts).ThenBy(r => r.Text, StringComparer.Ordinal)
                .Select(r => (r.Methods.Count == 0 ? r.Text : string.Join('|', r.Methods) + " " + r.Text, r.Accepts))
                .Distinct()
                .Take(MaxSuggestions),
        ];
        return new CloseRoutes([.. routes.Select(r => r.Text)], routes.Any(r => r.Accepts));
    }

    public IReadOnlyList<RouteMatch> FindRoutesForPath() =>
    [
        .. table.Entries
            .Where(e => e.Matcher.TryMatch(path, new RouteValueDictionary()))
            .Select(e => new RouteMatch(e.Text, e.Methods, e.ContentTypes)),
    ];

    /// <summary>The edits needed in the fixed segments, or null if the route is not close.</summary>
    private static int? Distance(RoutePattern pattern, string[] segments)
    {
        if (pattern.PathSegments.Count != segments.Length)
        {
            return null;
        }

        int total = 0;
        bool anyFixed = false;
        for (int i = 0; i < segments.Length; i++)
        {
            if (pattern.PathSegments[i] is not { IsSimple: true, Parts: [RoutePatternLiteralPart literal] })
            {
                continue;
            }

            anyFixed = true;
            int distance = EditDistance(literal.Content, segments[i]);
            if (distance > Math.Max(1, literal.Content.Length / 3))
            {
                return null;
            }

            total += distance;
        }

        return anyFixed ? total : null;
    }

    private static int EditDistance(string a, string b)
    {
        int[] previous = [.. Enumerable.Range(0, b.Length + 1)];
        for (int i = 1; i <= a.Length; i++)
        {
            int[] current = new int[b.Length + 1];
            current[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = char.ToUpperInvariant(a[i - 1]) == char.ToUpperInvariant(b[j - 1]) ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1], previous[j]) + 1, previous[j - 1] + cost);
            }

            previous = current;
        }

        return previous[^1];
    }
}
