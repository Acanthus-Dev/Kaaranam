using System.Text.Json;
using Kaaranam.Engine;
using Kaaranam.Hosting;
using Kaaranam.Masking;
using Microsoft.AspNetCore.Mvc;

namespace Kaaranam.Output;

/// <summary>Adds the "kaaranam" field to problem details.</summary>
internal static class ProblemDetailsWriter
{
    public const string FieldName = "kaaranam";

    /// <summary>Adds the field to problem details that the app or the framework is about to write.</summary>
    public static void TryAdd(RequestState state, ProblemDetails problem, int status, bool asDictionary)
    {
        try
        {
            if (state.Runtime.Options.Output.ResponseBody && state.Explain(status) is { Main: { } main } result)
            {
                Dictionary<string, object> field = CreateField(main, result, state.Runtime.Masker);

                // The framework's own JSON context knows JsonElement, so this works even without reflection.
                // Newtonsoft.Json cannot write a JsonElement.
                problem.Extensions[FieldName] = asDictionary ? field : JsonSerializer.SerializeToElement(field);
            }
        }
        catch (Exception exception)
        {
            state.Runtime.Errors.Report("body", exception);
        }
    }

    public static Dictionary<string, object> CreateField(RuleMatch main, ExplanationResult result, Masker masker)
    {
        MaskedText fix = masker.Level == MaskingLevel.Strict && main.Explanation.StrictBodyFixText is { } strict
            ? strict
            : main.Explanation.FixText;
        return new Dictionary<string, object>
        {
            ["rule"] = main.RuleId,
            ["confidence"] = main.Explanation.Confidence.ToString().ToLowerInvariant(),
            ["why"] = masker.Render(main.Explanation.WhyText),
            ["fix"] = masker.Render(fix),
            ["linked"] = result.Linked.Select(l => new Dictionary<string, string>
            {
                ["rule"] = l.RuleId,
                ["why"] = masker.Render(l.Explanation.WhyText),
            }).ToArray(),
        };
    }
}
