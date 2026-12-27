namespace Kaaranam;

/// <summary>
/// Explains one cause of a response. Rules are singletons, run synchronously and must not do any I/O.
/// </summary>
public interface IResponseRule
{
    /// <summary>
    /// The permanent ID of the rule, such as <c>ACME402.1</c>. IDs that start with <c>K</c> and a digit,
    /// <c>KCORS</c>, <c>KAPP</c> or <c>KNONE</c> are reserved.
    /// </summary>
    string Id { get; }

    /// <summary>Returns an explanation if this rule matches; otherwise <see langword="null"/>.</summary>
    /// <param name="evidence">The facts collected for the request.</param>
    Explanation? Explain(ResponseEvidence evidence);
}
