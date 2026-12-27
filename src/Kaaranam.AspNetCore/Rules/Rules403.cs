using Kaaranam.Engine;
using Kaaranam.Evidence;
using Kaaranam.Masking;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using static Kaaranam.Masking.MaskedText;
using static Kaaranam.Masking.MaskedValue;

namespace Kaaranam.Rules;

/// <summary>If several requirements failed, the first decides the rule and the others are listed.</summary>
internal abstract class RequirementRule(string id) : BuiltInRule(id, Producer.Authorization)
{
    protected static AuthorizationFact? Refused(ResponseEvidence evidence) =>
        evidence.Authorization is { Forbidden: true } fact ? fact : null;

    protected static string TypeName(IAuthorizationRequirement requirement) => RuleText.ShortType(requirement.GetType().FullName);

    /// <summary>Adds "Also not met: …" to both forms of the sentence.</summary>
    protected static MaskedText WithOthers(AuthorizationFact fact, string format, MaskedValue[] values, string whenHidden)
    {
        string[] others = [.. fact.FailedRequirements.Skip(1).Select(TypeName)];
        if (others.Length == 0)
        {
            return Of(format, values).IfHidden(whenHidden);
        }

        MaskedValue list = Name(string.Join(", ", others));
        return Of($"{format}. Also not met: {{{values.Length}}}", [.. values, list])
            .IfHidden(Of(whenHidden + ". Also not met: {0}", list));
    }
}

internal sealed class MissingRoleRule() : RequirementRule("K403.1")
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        Refused(evidence) is { RoleFoundInClaim: null, FailedRequirements: [RolesAuthorizationRequirement roles, ..] } fact
            ? Explanation.Create(
                Confidence.Certain,
                WithOthers(
                    fact, "This needs one of these roles: {0}", [Config(string.Join(", ", roles.AllowedRoles))],
                    "This needs a role that the user does not have"),
                "Give the user a role, or change the policy",
                """
                builder.Services.AddAuthorization(o =>
                    o.AddPolicy("<policy>", p => p.RequireRole("<role>")));
                """)
            : null;
}

internal sealed class MissingClaimRule() : RequirementRule("K403.2")
{
    private const string Sample =
        """
        builder.Services.AddAuthorization(o =>
            o.AddPolicy("<policy>", p => p.RequireClaim("<type>", "<value>")));
        """;

    public override Explanation? Explain(ResponseEvidence evidence)
    {
        if (Refused(evidence) is not { FailedRequirements: [ClaimsAuthorizationRequirement claim, ..] } fact)
        {
            return null;
        }

        string[] values = [.. claim.AllowedValues ?? []];
        MaskedText why = values.Length == 0
            ? WithOthers(fact, "This needs claim {0}", [Config(claim.ClaimType)], "This needs a claim that the user does not have")
            : WithOthers(
                fact, "This needs claim {0}, with one of: {1}",
                [Config(claim.ClaimType), Config(string.Join(", ", values)) with { ClaimType = claim.ClaimType }],
                "This needs a claim value that the user does not have");
        return Explanation.Create(Confidence.Certain, why, "Add the claim to the token, or change the policy", Sample);
    }
}

internal sealed class MisplacedRoleRule() : RequirementRule("K403.3")
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        if (Refused(evidence) is not
            { RoleFoundInClaim: { } claim, FailedRequirements: [RolesAuthorizationRequirement, ..] } fact)
        {
            return null;
        }

        return Explanation.Create(
            Confidence.Likely,
            WithOthers(
                fact, "The user has the role in claim {0}, but the app reads roles from {1}",
                [Config(claim), Config(fact.RoleClaimType)],
                "The user has the role, but in a claim that the app does not read roles from"),
            Of("Set RoleClaimType to {0}", Config(claim)).IfHidden("Set RoleClaimType to the claim that holds the roles"),
            """
            .AddJwtBearer(o =>
                o.TokenValidationParameters.RoleClaimType = "<claim>");
            """);
    }
}

internal sealed class RequirementNotMetRule() : RequirementRule("K403.4")
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        if (Refused(evidence) is not { } fact ||
            fact.FailedRequirements is [RolesAuthorizationRequirement or ClaimsAuthorizationRequirement, ..])
        {
            return null;
        }

        string? requirement = fact.FailedRequirements.Count > 0
            ? TypeName(fact.FailedRequirements[0])
            : fact.Reasons.FirstOrDefault(r => r.Handler is not null)?.Handler;
        string[] reasons = [.. fact.Reasons.Select(r => r.Message.TrimEnd('.')).Where(m => m.Length > 0)];

        if (requirement is null)
        {
            return Explanation.Create(
                Confidence.Certain, "An authorization handler refused the request without giving a reason",
                "Look for context.Fail() in the app's authorization handlers. Use context.Fail(reason) to have the reason shown here");
        }

        string notMet = fact.FailedRequirements.Count > 0 ? "Requirement {0} was not met" : "Handler {0} refused the request";
        MaskedValue name = Name(requirement);
        MaskedValue[] others = fact.FailedRequirements.Count > 1
            ? [Name(string.Join(", ", fact.FailedRequirements.Skip(1).Select(TypeName)))]
            : [];
        string also = others.Length > 0 ? ". Also not met: {1}" : "";

        return reasons.Length == 0
            ? Explanation.Create(
                Confidence.Certain, Of(notMet + also, [name, .. others]),
                "Look in its handler. Call context.Fail(reason) there to have the reason shown here")
            : Explanation.Create(
                Confidence.Certain,
                Of($"{notMet}: {{{1 + others.Length}}}{also}", [name, .. others, Message(string.Join("; ", reasons))])
                    .IfHidden(Of(notMet + also, [name, .. others])),
                "Look in its handler");
    }
}

internal sealed class HttpsRequiredRule() : BuiltInRule("K403.5", Producer.App, specificity: 150)
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        evidence is { StatusCode: 403, IsHttps: false, Mvc: { StatusCode: 403, RequiresHttps: true } }
            ? Explanation.Create(Confidence.Likely, "This action accepts HTTPS only", "Call the https address")
            : null;
}

internal sealed class WebSocketOriginRule() : BuiltInRule("K403.6", Producer.App)
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        evidence is { StatusCode: 403, IsWebSocketRequest: true, Origin: { } origin, EndpointRan: false }
            ? Explanation.Create(
                Confidence.Likely,
                Of("WebSocket origin {0} is not allowed", Config(origin)).IfHidden("The WebSocket request's origin is not allowed"),
                "Add it to WebSocketOptions.AllowedOrigins")
            : null;
}

internal sealed class EndpointReturned403Rule() : BuiltInRule("K403.7", Producer.App | Producer.Authorization, RuleKind.Fallback)
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        evidence is { StatusCode: 403, EndpointRan: true, Authorization: null }
            ? Explanation.Create(
                Confidence.Certain, Of("{0} returned 403 itself", Name(evidence.EndpointName)), "Look in that handler")
            : null;
}
