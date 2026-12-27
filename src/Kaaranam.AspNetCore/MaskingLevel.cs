namespace Kaaranam;

/// <summary>How much detail explanations may show. Secrets are hidden at every level.</summary>
public enum MaskingLevel
{
    /// <summary>Show everything except secrets.</summary>
    Off,

    /// <summary>Show settings, and partly hide personal data and submitted values.</summary>
    Standard,

    /// <summary>Show only safe names, such as rule IDs, route patterns and type names.</summary>
    Strict,
}
