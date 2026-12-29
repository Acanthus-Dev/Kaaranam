using Kaaranam.Engine;
using Kaaranam.Evidence;
using Kaaranam.Masking;
using static Kaaranam.Masking.MaskedText;
using static Kaaranam.Masking.MaskedValue;

namespace Kaaranam.Rules;

internal sealed class NoRouteRule() : BuiltInRule("K404.1", Producer.Routing, RuleKind.Fallback)
{
    private const string CheckRoutes = "Check the address and the route patterns of the app";

    public override Explanation? Explain(ResponseEvidence evidence)
    {
        if (evidence is not { StatusCode: 404, EndpointName: null })
        {
            return null;
        }

        CloseRoutes? close = evidence.Routes?.FindCloseRoutes();
        MaskedValue routes = Name(string.Join(", ", close?.Routes ?? []));
        MaskedText fix =
            close is not { Routes.Count: > 0 } ? CheckRoutes :
            close.AnyAcceptsMethod ? Of("Did you mean: {0}", routes) :
            Of("No close route accepts {0}. Did you mean: {1}", Name(evidence.Method), routes);
        return Explanation.Create(
            Confidence.Certain,
            Of("No route matches {0} {1}", Name(evidence.Method), Input(evidence.Path))
                .IfHidden(Of("No route matches this {0} request", Name(evidence.Method))),
            fix,
            strictBodyFix: CheckRoutes);
    }
}

internal sealed class ConstraintRule() : BuiltInRule("K404.2", Producer.Routing)
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        if (evidence is not { StatusCode: 404, EndpointName: null } || evidence.Routes?.FindConstraintMiss() is not { } miss)
        {
            return null;
        }

        return Explanation.Create(
            Confidence.Certain,
            Of("{0} fits {1}, but {2} does not meet {3}",
                    Input(evidence.Path), Name(miss.Route), Input(miss.Value, miss.Parameter), Name(miss.Constraint))
                .IfHidden(Of("The path fits {0}, but the value of {1} does not meet {2}",
                    Name(miss.Route), Name(miss.Parameter), Name(miss.Constraint))),
            "Send a valid value, or change the constraint");
    }
}

internal sealed class EndpointReturned404Rule() : BuiltInRule("K404.3", Producer.App)
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        evidence is { StatusCode: 404, EndpointRan: true }
            ? Explanation.Create(
                Confidence.Certain,
                Of("The route is correct. {0} returned 404, so the item was probably not found", Name(evidence.EndpointName)),
                "Check the ID and the data")
            : null;
}

internal sealed class StaticFileRule() : BuiltInRule("K404.4", Producer.Routing)
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        if (evidence is not { StatusCode: 404, EndpointName: null } ||
            !System.IO.Path.HasExtension(evidence.Path[(evidence.Path.LastIndexOf('/') + 1)..]))
        {
            return null;
        }

        return Explanation.Create(
            Confidence.Likely,
            Of("No static file was found at {0}", Input(evidence.Path)).IfHidden("No static file was found at this path"),
            "Check wwwroot, the letter case and UseStaticFiles()");
    }
}
