using Kaaranam.Masking;

namespace Kaaranam.Engine;

internal sealed record RuleMatch(string RuleId, Explanation Explanation);

/// <summary>The engine's answer for one response.</summary>
/// <param name="Main">The main explanation, or null when no rule matched.</param>
/// <param name="Linked">Causes that go with the main explanation.</param>
/// <param name="Evidence">The evidence that the answer is based on.</param>
internal sealed record ExplanationResult(RuleMatch? Main, IReadOnlyList<RuleMatch> Linked, ResponseEvidence Evidence)
{
    /// <summary>Stands in for a rule ID in the log when no rule matched.</summary>
    public const string NoRuleId = "KNONE";

    /// <summary>The evidence in words, for a response that no rule explains.</summary>
    public MaskedText DescribeEvidence(Producer producer)
    {
        var facts = new List<string> { "stopped at: {0}" };
        var values = new List<MaskedValue> { MaskedValue.Name(producer.ToString()) };

        Add("endpoint", Evidence.MatchedEndpoint);
        if (Evidence.EndpointName is not null)
        {
            Add("endpoint ran", Evidence.EndpointRan ? "yes" : "no");
        }

        Add("exception", Evidence.Exception?.GetType().Name);
        Add("binding", Evidence.Binding?.Event);
        Add("result", Evidence.Mvc?.ResultType);
        if (Evidence.Authentication.Count > 0)
        {
            // The result comes first: a word after "Bearer " or "ApiKey: " looks like a secret and would be hidden.
            Add("authentication", string.Join(", ", Evidence.Authentication.Select(a => $"{a.Outcome} ({a.Scheme})")));
        }

        return MaskedText.Of(string.Join("; ", facts), [.. values]);

        void Add(string name, string? value)
        {
            if (!string.IsNullOrEmpty(value))
            {
                facts.Add($"{name}: {{{values.Count}}}");
                values.Add(MaskedValue.Name(value));
            }
        }
    }
}
