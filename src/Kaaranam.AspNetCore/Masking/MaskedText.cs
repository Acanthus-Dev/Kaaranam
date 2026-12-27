using System.Globalization;

namespace Kaaranam.Masking;

/// <summary>The masking classes in docs/OUTPUT-AND-MASKING.md.</summary>
internal enum MaskClass
{
    Name,
    Input,
    Personal,
    Configuration,
    ExceptionText,
}

/// <summary>A value inside a sentence, with what is needed to decide whether it may be shown.</summary>
/// <param name="Class">The masking class.</param>
/// <param name="Text">The raw value.</param>
/// <param name="SafeText">For exception text: the type name shown instead in Strict.</param>
/// <param name="Field">The field the value belongs to. A secret field hides the value at every level.</param>
/// <param name="ClaimType">The claim the value belongs to.</param>
internal readonly record struct MaskedValue(
    MaskClass Class, string? Text, string? SafeText = null, string? Field = null, string? ClaimType = null)
{
    public static MaskedValue Name(string? text) => new(MaskClass.Name, text);

    public static MaskedValue Name(int number) => new(MaskClass.Name, number.ToString(CultureInfo.InvariantCulture));

    public static MaskedValue Input(string? text, string? field = null) => new(MaskClass.Input, text, Field: field);

    public static MaskedValue Config(string? text) => new(MaskClass.Configuration, text);

    public static MaskedValue Message(Exception exception) =>
        new(MaskClass.ExceptionText, exception.Message, SafeText: exception.GetType().Name);

    public static MaskedValue Message(string? text, string? field = null) => new(MaskClass.ExceptionText, text, Field: field);
}

/// <summary>
/// A sentence with classified values. The format is Kaaranam's own text; everything that comes from the app,
/// the framework or the caller must be a value, so that masking and secret removal reach it.
/// </summary>
internal sealed class MaskedText
{
    private MaskedText(string format, MaskedValue[] values, MaskedText? whenHidden, bool isUntrusted)
    {
        Format = format;
        Values = values;
        WhenHidden = whenHidden;
        IsUntrusted = isUntrusted;
    }

    public string Format { get; }

    public MaskedValue[] Values { get; }

    /// <summary>Used instead if any value is fully hidden, so that the sentence still makes sense.</summary>
    public MaskedText? WhenHidden { get; }

    /// <summary>The whole text comes from a custom rule, so secrets must be removed from all of it.</summary>
    public bool IsUntrusted { get; }

    public static implicit operator MaskedText(string text) => new(text, [], null, isUntrusted: false);

    public static MaskedText Untrusted(string text) => new(text, [], null, isUntrusted: true);

    public static MaskedText Of(string format, params MaskedValue[] values) => new(format, values, null, isUntrusted: false);

    public MaskedText IfHidden(MaskedText alternative) => new(Format, Values, alternative, IsUntrusted);

    /// <summary>A form without any values. Outputs use <see cref="Masker"/> instead.</summary>
    public override string ToString()
    {
        if (Values.Length == 0)
        {
            return Format;
        }

        return WhenHidden?.ToString() ??
            string.Format(CultureInfo.InvariantCulture, Format, [.. Values.Select(_ => (object)Masker.Hidden)]);
    }
}
