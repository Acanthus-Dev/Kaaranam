namespace Kaaranam.Engine;

/// <summary>The part of the pipeline that produced the response.</summary>
[Flags]
internal enum Producer
{
    Server = 1,
    Exception = 2,
    Limit = 4,
    Routing = 8,
    Authorization = 16,
    Binding = 32,
    App = 64,
    Timeout = 128,
    Any = Server | Exception | Timeout | Limit | Routing | Authorization | Binding | App,
}

internal enum RuleKind
{
    /// <summary>Competes to be the main explanation.</summary>
    Main,

    /// <summary>Its condition is "no other rule matched", so it is only asked when that is true.</summary>
    Fallback,

    /// <summary>Main explanation of a successful response; linked to the main explanation of an error.</summary>
    Cors,

    /// <summary>Never the main explanation.</summary>
    LinkedOnly,
}

/// <summary>What the engine needs to know about a built-in rule, on top of the public contract.</summary>
internal abstract class BuiltInRule(string id, Producer producers, RuleKind kind = RuleKind.Main, int specificity = 100)
    : IResponseRule
{
    public string Id { get; } = id;

    public Producer Producers { get; } = producers;

    public RuleKind Kind { get; } = kind;

    /// <summary>Decides between rules with the same confidence. Higher wins.</summary>
    public int Specificity { get; } = specificity;

    public abstract Explanation? Explain(ResponseEvidence evidence);
}
