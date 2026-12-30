using System.Text.RegularExpressions;
using Kaaranam.Hosting;

namespace Kaaranam.Engine;

/// <summary>Finds the producer of a response, runs its rules and chooses one explanation.</summary>
internal sealed partial class ExplanationEngine
{
    private readonly List<BuiltInRule> _builtIn;
    private readonly List<(string Id, IResponseRule Rule)> _custom = [];
    private readonly InternalErrors _errors;
    private readonly bool _hints;

    public ExplanationEngine(IEnumerable<IResponseRule> rules, KaaranamOptions options, InternalErrors errors)
    {
        _errors = errors;
        _hints = options.Output.Hints;
        var disabled = new HashSet<string>(options.DisabledRules, StringComparer.OrdinalIgnoreCase);
        var known = new HashSet<string>(PackagedRuleIds, StringComparer.OrdinalIgnoreCase);

        var enabled = new List<BuiltInRule>();
        foreach (IResponseRule rule in rules)
        {
            string id;
            try
            {
                id = rule.Id;
            }
            catch (Exception exception)
            {
                errors.Report(rule.GetType().Name, exception);
                continue;
            }

            if (rule is BuiltInRule builtIn)
            {
                known.Add(id);
                if (!disabled.Contains(id))
                {
                    enabled.Add(builtIn);
                }
            }
            else if (string.IsNullOrWhiteSpace(id) || ReservedId().IsMatch(id))
            {
                Problems.Add($"The rule {rule.GetType().Name} was not added, because its ID '{id}' is reserved or empty.");
            }
            else
            {
                known.Add(id);
                if (!disabled.Contains(id))
                {
                    _custom.Add((id, rule));
                }
            }
        }

        _builtIn = [.. enabled.OrderByDescending(r => r.Specificity)];
        Problems.AddRange(disabled.Where(id => !known.Contains(id))
            .Select(id => $"DisabledRules contains '{id}', which is not a known rule."));
    }

    /// <summary>Rules of Kaaranam.JwtBearer. Disabling one is fine, even when that package is not installed.</summary>
    private static readonly string[] PackagedRuleIds = ["K401.3", "K401.4", "K401.5", "K401.6", "K401.7"];

    /// <summary>Configuration problems to report at startup.</summary>
    public List<string> Problems { get; } = [];

    public IEnumerable<string> RuleIds => [.. _builtIn.Select(r => r.Id), .. _custom.Select(r => r.Id)];

    public static Producer FindProducer(ResponseEvidence evidence)
    {
        if (evidence.RejectedByServer)
        {
            return Producer.Server;
        }

        if (evidence.Exception is not null)
        {
            return Producer.Exception;
        }

        if (evidence.TimedOut || evidence.WronglyAborted)
        {
            return Producer.Timeout;
        }

        if (evidence.RateLimited || evidence.HostRejected)
        {
            return Producer.Limit;
        }

        if (evidence.RoutingReplacedEndpoint || (evidence.StatusCode == 404 && evidence.EndpointName is null))
        {
            return Producer.Routing;
        }

        if (evidence.Challenged || evidence.Forbidden)
        {
            return Producer.Authorization;
        }

        if (evidence.Binding is not null ||
            (evidence.StatusCode == 400 &&
                (evidence.ValidationErrors is not null || evidence.InvalidMvcJson || evidence.AntiforgeryInvalid ||
                    evidence.Mvc is { AntiforgeryFailed: true } or { Errors.Count: > 0 })))
        {
            return Producer.Binding;
        }

        return Producer.App;
    }

    /// <summary>Returns null when there is nothing to say, which is normal for a successful response.</summary>
    public ExplanationResult? Explain(ResponseEvidence evidence)
    {
        List<RuleMatch> cors = Run(_builtIn.Where(r => r.Kind == RuleKind.Cors), evidence);

        if (!evidence.IsError)
        {
            RuleMatch? main = cors.FirstOrDefault() ??
                (_hints ? RunCustom(evidence).FirstOrDefault(m => m.Explanation.Confidence == Confidence.Hint) : null);
            return main is null ? null : new ExplanationResult(main, [.. cors.Skip(1)], evidence);
        }

        Producer producer = FindProducer(evidence);
        RuleMatch? best = Best(
            RunCustom(evidence),
            Run(_builtIn.Where(r => r.Kind == RuleKind.Main && r.Producers.HasFlag(producer)), evidence));
        best ??= Best(
            [], Run(_builtIn.Where(r => r.Kind == RuleKind.Fallback && r.Producers.HasFlag(producer)), evidence));

        List<RuleMatch> linked = Run(_builtIn.Where(r => r.Kind == RuleKind.LinkedOnly), evidence);
        return new ExplanationResult(best, [.. linked, .. cors], evidence);
    }

    /// <summary>Confidence decides first, then a custom rule, then specificity. Both lists are already in order.</summary>
    private RuleMatch? Best(List<RuleMatch> custom, List<RuleMatch> builtIn) =>
        custom.Concat(builtIn)
            .Where(m => _hints || m.Explanation.Confidence != Confidence.Hint)
            .MinBy(m => m.Explanation.Confidence);

    private List<RuleMatch> Run(IEnumerable<BuiltInRule> rules, ResponseEvidence evidence)
    {
        var matches = new List<RuleMatch>();
        foreach (BuiltInRule rule in rules)
        {
            Run(rule.Id, rule, evidence, matches);
        }

        return matches;
    }

    private List<RuleMatch> RunCustom(ResponseEvidence evidence)
    {
        var matches = new List<RuleMatch>();
        foreach ((string id, IResponseRule rule) in _custom)
        {
            Run(id, rule, evidence, matches);
        }

        return matches;
    }

    private void Run(string id, IResponseRule rule, ResponseEvidence evidence, List<RuleMatch> matches)
    {
        try
        {
            if (rule.Explain(evidence) is { } explanation)
            {
                matches.Add(new RuleMatch(id, explanation));
            }
        }
        catch (Exception exception)
        {
            _errors.Report("rule " + id, exception);
        }
    }

    [GeneratedRegex(@"^(K\d|KCORS|KAPP|KNONE)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ReservedId();
}
