using System.Globalization;

namespace Kaaranam.Masking;

/// <summary>Turns classified text into text that is safe to output.</summary>
internal sealed class Masker
{
    public const string Hidden = "***";

    private const int MaxValueLength = 500;

    private readonly HashSet<string> _hiddenClaimTypes;

    public Masker(KaaranamMaskingOptions options)
    {
        Level = options.Level;
        Scrubber = new SecretScrubber(options.Fields, options.Patterns);
        _hiddenClaimTypes = new HashSet<string>(options.ClaimTypes, StringComparer.OrdinalIgnoreCase);
    }

    public MaskingLevel Level { get; }

    public SecretScrubber Scrubber { get; }

    public string Render(MaskedText text)
    {
        if (text.IsUntrusted)
        {
            return Clean(Scrubber.Scrub(text.Format));
        }

        if (text.Values.Length == 0)
        {
            return text.Format;
        }

        var parts = new object[text.Values.Length];
        bool anyHidden = false;
        for (int i = 0; i < parts.Length; i++)
        {
            string part = Render(text.Values[i]);
            anyHidden |= part == Hidden;
            parts[i] = part;
        }

        return anyHidden && text.WhenHidden is { } alternative
            ? Render(alternative)
            : string.Format(CultureInfo.InvariantCulture, text.Format, parts);
    }

    public string Render(MaskedValue value)
    {
        if (string.IsNullOrEmpty(value.Text) ||
            (value.Field is not null && Scrubber.IsSecretField(value.Field)) ||
            (value.ClaimType is not null && _hiddenClaimTypes.Contains(value.ClaimType)))
        {
            return Hidden;
        }

        switch (value.Class)
        {
            case MaskClass.Name:
            case MaskClass.Configuration when Level != MaskingLevel.Strict:
            case MaskClass.ExceptionText when Level != MaskingLevel.Strict:
            case MaskClass.Input or MaskClass.Personal when Level == MaskingLevel.Off:
                return Clean(Scrubber.Scrub(value.Text));

            case MaskClass.Input or MaskClass.Personal when Level == MaskingLevel.Standard:
                string scrubbed = Clean(Scrubber.Scrub(value.Text));
                return scrubbed.Length <= 4 || scrubbed.StartsWith('*') ? Hidden : scrubbed[..2] + Hidden;

            case MaskClass.ExceptionText when value.SafeText is not null:
                return value.SafeText;

            default:
                return Hidden;
        }
    }

    /// <summary>Keeps values on one line, so that a caller cannot forge log entries.</summary>
    private static string Clean(string text)
    {
        if (text.Length > MaxValueLength)
        {
            text = string.Concat(text.AsSpan(0, MaxValueLength), "…");
        }

        return text.Any(char.IsControl)
            ? string.Join(' ', new string([.. text.Select(c => char.IsControl(c) ? ' ' : c)])
                .Split(' ', StringSplitOptions.RemoveEmptyEntries))
            : text;
    }
}
