namespace Kaaranam;

/// <summary>How sure an explanation is.</summary>
public enum Confidence
{
    /// <summary>The framework reported this exact cause.</summary>
    Certain,

    /// <summary>The evidence fits, but another cause is possible.</summary>
    Likely,

    /// <summary>Unusual, but it may be intentional. Not shown unless hints are turned on.</summary>
    Hint,
}
