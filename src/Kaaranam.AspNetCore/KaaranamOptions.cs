namespace Kaaranam;

/// <summary>Settings for Kaaranam. Defaults depend on the environment.</summary>
public sealed class KaaranamOptions
{
    /// <summary>Turns Kaaranam on or off. On by default.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Where explanations are written.</summary>
    public KaaranamOutputOptions Output { get; } = new();

    /// <summary>What explanations may show.</summary>
    public KaaranamMaskingOptions Masking { get; } = new();

    /// <summary>Path prefixes that Kaaranam leaves alone, such as <c>/health</c>.</summary>
    public IList<string> IgnoredPaths { get; } = [];

    /// <summary>Status codes that are never explained.</summary>
    public IList<int> IgnoredStatusCodes { get; } = [];

    /// <summary>IDs of rules that must not run.</summary>
    public IList<string> DisabledRules { get; } = [];

    /// <summary>Decides every default that depends on the environment.</summary>
    internal bool IsDevelopment
    {
        get;
        set
        {
            field = value;
            Output.IsDevelopment = value;
            Masking.IsDevelopment = value;
        }
    }

    /// <summary>Problems found while reading configuration, reported once at startup.</summary>
    internal List<string> ConfigurationProblems { get; } = [];
}

/// <summary>Where explanations are written.</summary>
public sealed class KaaranamOutputOptions
{
    // Null means "not set": the default for the environment is used.
    private bool? _responseHeader;
    private bool? _responseBody;
    private bool? _codeSamples;
    private TimeSpan? _repeatWindow;

    internal KaaranamOutputOptions()
    {
    }

    internal bool IsDevelopment { get; set; }

    /// <summary>Writes explanations to the app's logs. On by default.</summary>
    public bool Log { get; set; } = true;

    /// <summary>Adds the <c>X-Kaaranam</c> header with the rule ID. By default on in Development only.</summary>
    public bool ResponseHeader
    {
        get => _responseHeader ?? IsDevelopment;
        set => _responseHeader = value;
    }

    /// <summary>Adds the explanation to problem details responses. By default on in Development only.</summary>
    public bool ResponseBody
    {
        get => _responseBody ?? IsDevelopment;
        set => _responseBody = value;
    }

    /// <summary>Adds code samples to the log. By default on in Development only.</summary>
    public bool CodeSamples
    {
        get => _codeSamples ?? IsDevelopment;
        set => _codeSamples = value;
    }

    /// <summary>Shows notes about responses that are unusual, but may be intentional. Off by default.</summary>
    public bool Hints { get; set; }

    /// <summary>
    /// The same problem on the same route is logged once in this time. Zero turns this off.
    /// The default is zero in Development and 60 seconds elsewhere.
    /// </summary>
    public TimeSpan RepeatWindow
    {
        get => _repeatWindow ?? (IsDevelopment ? TimeSpan.Zero : TimeSpan.FromSeconds(60));
        set => _repeatWindow = value;
    }
}

/// <summary>What explanations may show. Secrets are hidden whatever is set here.</summary>
public sealed class KaaranamMaskingOptions
{
    private MaskingLevel? _level;

    internal KaaranamMaskingOptions()
    {
    }

    internal bool IsDevelopment { get; set; }

    /// <summary>
    /// The masking level. The default is <see cref="MaskingLevel.Standard"/> in Development
    /// and <see cref="MaskingLevel.Strict"/> elsewhere.
    /// </summary>
    public MaskingLevel Level
    {
        get => _level ?? (IsDevelopment ? MaskingLevel.Standard : MaskingLevel.Strict);
        set => _level = value;
    }

    /// <summary>
    /// Names of fields whose values are secret. Starts with the built-in names, which stay secret even if removed here.
    /// </summary>
    public IList<string> Fields { get; } = [.. Kaaranam.Masking.SecretScrubber.DefaultFields];

    /// <summary>Claim types whose values are always hidden.</summary>
    public IList<string> ClaimTypes { get; } = [];

    /// <summary>Regular expressions for more text to hide.</summary>
    public IList<string> Patterns { get; } = [];
}
