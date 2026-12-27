using Kaaranam.Engine;
using static Kaaranam.Masking.MaskedText;
using static Kaaranam.Masking.MaskedValue;

namespace Kaaranam.Rules;

internal sealed class OriginNotAllowedRule() : BuiltInRule("KCORS.1", Producer.Any, RuleKind.Cors)
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        // Browsers send Origin on same-origin POST requests too, but do not block the response.
        evidence is { Cors: { OriginAllowed: false, Origin: { } origin }, IsSameOrigin: false }
            ? Explanation.Create(
                Confidence.Certain,
                Of("Origin {0} is not in the CORS policy, so the browser blocks the response", Config(origin))
                    .IfHidden("The request's origin is not in the CORS policy, so the browser blocks the response"),
                "Add that exact origin, with scheme and port and no trailing slash",
                """
                builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
                    .WithOrigins("https://<your-site>")));
                """)
            : null;
}

internal sealed class PreflightNotAllowedRule() : BuiltInRule("KCORS.2", Producer.Any, RuleKind.Cors)
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        if (evidence.Cors is not { IsPreflight: true, OriginAllowed: true, NotAllowed: { } item } cors)
        {
            return null;
        }

        return Explanation.Create(
            Confidence.Certain,
            Of("The CORS policy does not allow {0}", Name(item)),
            cors.NotAllowedIsMethod ? "Add it with WithMethods" : "Add it with WithHeaders",
            cors.NotAllowedIsMethod
                ? """policy.WithMethods("GET", "POST", "<method>");"""
                : """policy.WithHeaders("Content-Type", "<header>");""");
    }
}

internal sealed class CorsNotEvaluatedRule() : BuiltInRule("KCORS.3", Producer.Any, RuleKind.LinkedOnly)
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        evidence is { Origin: not null, IsSameOrigin: false, Cors: null, NoCorsPolicy: false, StatusCode: >= 400 }
            ? Explanation.Create(
                Confidence.Likely,
                "The browser will report a CORS error, but the real problem is the main explanation above",
                "Fix that first. Then place UseCors() before the middleware that rejected the request")
            : null;
}

internal sealed class NoCorsPolicyRule() : BuiltInRule("KCORS.4", Producer.Any, RuleKind.Cors)
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        evidence.NoCorsPolicy
            ? Explanation.Create(
                Confidence.Certain, "CORS ran, but no policy was found", "Add a default policy, or correct the policy name")
            : null;
}
