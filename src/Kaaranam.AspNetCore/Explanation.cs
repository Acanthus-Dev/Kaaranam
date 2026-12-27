using Kaaranam.Masking;

namespace Kaaranam;

/// <summary>Why a response was sent, and how to fix it.</summary>
public sealed class Explanation
{
    private Explanation(Confidence confidence, MaskedText why, MaskedText fix, string? codeSample)
    {
        Confidence = confidence;
        WhyText = why;
        FixText = fix;
        CodeSample = codeSample;
    }

    /// <summary>How sure the explanation is.</summary>
    public Confidence Confidence { get; }

    /// <summary>The cause.</summary>
    public string Why => WhyText.ToString();

    /// <summary>What to do about it.</summary>
    public string Fix => FixText.ToString();

    /// <summary>A short code sample for the fix, if there is one.</summary>
    public string? CodeSample { get; }

    internal MaskedText WhyText { get; }

    internal MaskedText FixText { get; }

    /// <summary>Replaces the fix in the response body in Strict, where callers must not learn about other routes.</summary>
    internal MaskedText? StrictBodyFixText { get; init; }

    /// <summary>Creates an explanation for a cause that is known for sure.</summary>
    /// <param name="why">The cause.</param>
    /// <param name="fix">What to do about it.</param>
    /// <param name="codeSample">An optional short code sample.</param>
    public static Explanation Certain(string why, string fix, string? codeSample = null) =>
        FromText(Confidence.Certain, why, fix, codeSample);

    /// <summary>Creates an explanation for a cause that fits the evidence, but is not proven.</summary>
    /// <param name="why">The probable cause.</param>
    /// <param name="fix">What to check or change.</param>
    /// <param name="codeSample">An optional short code sample.</param>
    public static Explanation Likely(string why, string fix, string? codeSample = null) =>
        FromText(Confidence.Likely, why, fix, codeSample);

    /// <summary>Creates a note about something unusual that may be intentional.</summary>
    /// <param name="why">What is unusual.</param>
    /// <param name="fix">What to check.</param>
    /// <param name="codeSample">An optional short code sample.</param>
    public static Explanation Hint(string why, string fix, string? codeSample = null) =>
        FromText(Confidence.Hint, why, fix, codeSample);

    internal static Explanation Create(
        Confidence confidence, MaskedText why, MaskedText fix, string? codeSample = null, MaskedText? strictBodyFix = null) =>
        new(confidence, why, fix, codeSample) { StrictBodyFixText = strictBodyFix };

    private static Explanation FromText(Confidence confidence, string why, string fix, string? codeSample)
    {
        ArgumentNullException.ThrowIfNull(why);
        ArgumentNullException.ThrowIfNull(fix);
        return new Explanation(confidence, MaskedText.Untrusted(why), MaskedText.Untrusted(fix), codeSample);
    }
}
