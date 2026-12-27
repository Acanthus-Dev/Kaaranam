using System.Collections;
using System.Text;
using Kaaranam.Engine;
using Kaaranam.Masking;
using Microsoft.Extensions.Logging;

namespace Kaaranam.Output;

/// <summary>Writes explanations to the app's logs, under the category "Kaaranam".</summary>
internal sealed class LogWriter(ILogger logger, Masker masker, KaaranamOutputOptions options, RepeatSuppressor suppressor)
{
    private static readonly EventId _event = new(1, "Explanation");

    public void Write(ExplanationResult result, string? traceId)
    {
        ResponseEvidence evidence = result.Evidence;
        LogLevel level =
            result.Main?.Explanation.Confidence == Confidence.Hint ? LogLevel.Debug :
            evidence.StatusCode >= 500 || evidence.ExceptionEscaped && evidence.BadRequest is null ? LogLevel.Warning :
            LogLevel.Information;
        string rule = result.Main?.RuleId ?? ExplanationResult.NoRuleId;

        if (!logger.IsEnabled(level) ||
            !suppressor.ShouldWrite(rule, evidence.RoutePattern ?? "", out int skipped))
        {
            return;
        }

        string route = DescribeRoute(evidence);
        string confidence = result.Main?.Explanation.Confidence.ToString() ?? "None";
        string why = result.Main is { } main ? masker.Render(main.Explanation.WhyText) : "No explanation available";
        string fix = result.Main is { } known ? masker.Render(known.Explanation.FixText) : "";
        string? found = result.Main is null
            ? masker.Render(result.DescribeEvidence(ExplanationEngine.FindProducer(evidence)))
            : null;
        string? sample = options.CodeSamples ? result.Main?.Explanation.CodeSample : null;
        if (sample is not null && result.Main!.Explanation.WhyText.IsUntrusted)
        {
            sample = masker.Scrubber.Scrub(sample);
        }

        List<(string Id, string Why)> linked = [.. result.Linked.Select(l => (l.RuleId, masker.Render(l.Explanation.WhyText)))];
        string label = result.Main?.Explanation.Confidence switch
        {
            Confidence.Likely => "Probably",
            Confidence.Hint => "Note",
            _ => "Why",
        };

        string message = options.IsDevelopment ? FormatLines() : FormatOneLine();
        var state = new State(message)
        {
            { "RuleId", rule },
            { "Confidence", confidence },
            { "StatusCode", evidence.StatusCode },
            { "Method", evidence.Method },
            { "Route", route },
            { "Why", why },
            { "Fix", fix },
            { "LinkedRules", string.Join(',', linked.Select(l => l.Id)) },
            { "TraceId", traceId },
        };
        AddIfPresent("Evidence", found);
        AddIfPresent("CodeSample", sample);
        if (skipped > 0)
        {
            state.Add("Skipped", skipped);
        }

        state.Add("{OriginalFormat}", "{StatusCode} {Method} {Route} {RuleId} {Confidence}: {Why} {Fix}");
        logger.Log(level, _event, state, null, static (s, _) => s.ToString());

        void AddIfPresent(string name, string? value)
        {
            if (value is not null)
            {
                state.Add(name, value);
            }
        }

        string Request() => evidence.Method.Length == 0
            ? $"{evidence.StatusCode} request rejected by the server"
            : $"{evidence.StatusCode} {evidence.Method} {route}";

        string FormatLines()
        {
            var text = new StringBuilder();
            text.Append(Request()).Append("   ").Append(rule).Append("   ").Append(confidence);
            if (found is not null)
            {
                text.Append("\nNo explanation available\nEvidence: ").Append(found);
            }
            else
            {
                string indent = new(' ', Math.Max(label.Length + 2, 6));
                text.Append('\n').Append((label + ":").PadRight(indent.Length)).Append(why);
                text.Append('\n').Append("Fix:".PadRight(indent.Length)).Append(fix);
                foreach (string line in sample?.ReplaceLineEndings("\n").Split('\n') ?? [])
                {
                    text.Append('\n').Append(indent).Append(line);
                }
            }

            foreach ((string id, string linkedWhy) in linked)
            {
                text.Append("\nAlso: ").Append(id).Append("  ").Append(linkedWhy);
            }

            if (skipped > 0)
            {
                text.Append("\nSkipped: ").Append(skipped).Append(" similar since the last entry");
            }

            return text.ToString();
        }

        string FormatOneLine()
        {
            var text = new StringBuilder();
            text.Append(Request()).Append(' ').Append(rule).Append(' ').Append(confidence).Append(". ");
            text.Append(found is null ? $"{label}: {why}. Fix: {fix}." : $"{why}. Evidence: {found}.");
            if (sample is not null)
            {
                text.Append(" Example: ").AppendJoin(' ', sample.ReplaceLineEndings("\n").Split('\n').Select(l => l.Trim()));
            }

            foreach ((string id, string linkedWhy) in linked)
            {
                text.Append(" Also: ").Append(id).Append(' ').Append(linkedWhy).Append('.');
            }

            if (skipped > 0)
            {
                text.Append(" Skipped ").Append(skipped).Append(" similar.");
            }

            return traceId is null ? text.ToString() : text.Append(" TraceId: ").Append(traceId).ToString();
        }
    }

    /// <summary>The route pattern when there is one, because a raw path can contain personal data.</summary>
    private string DescribeRoute(ResponseEvidence evidence)
    {
        if (evidence.RoutePattern is { } pattern)
        {
            return "/" + pattern.TrimStart('~', '/');
        }

        return masker.Render(MaskedText.Of("{0}", MaskedValue.Input(evidence.Path)).IfHidden("an unknown path"));
    }

    /// <summary>Structured values for log stores, and the finished text for the console.</summary>
    private sealed class State(string message) : IReadOnlyList<KeyValuePair<string, object?>>
    {
        private readonly List<KeyValuePair<string, object?>> _values = [];

        public int Count => _values.Count;

        public KeyValuePair<string, object?> this[int index] => _values[index];

        public void Add(string name, object? value) => _values.Add(new(name, value));

        public IEnumerator<KeyValuePair<string, object?>> GetEnumerator() => _values.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        public override string ToString() => message;
    }
}
