using Kaaranam.Engine;
using Kaaranam.Evidence;
using static Kaaranam.Masking.MaskedText;
using static Kaaranam.Masking.MaskedValue;

namespace Kaaranam.Rules;

internal sealed class NoCredentialsRule() : BuiltInRule("K401.1", Producer.Authorization)
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        evidence is { Challenged: true, HasAuthorizationHeader: false, Authentication.Count: > 0 } &&
        evidence.Authentication.All(a => a is { Outcome: AuthenticationOutcome.NoResult, HasCookie: false })
            ? Explanation.Create(
                Confidence.Certain, "No credentials were sent", "Send Authorization: Bearer <token>, or sign in first")
            : null;
}

internal sealed class HeaderNotReadRule() : BuiltInRule("K401.2", Producer.Authorization)
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        if (evidence is not { Challenged: true, HasAuthorizationHeader: true, Authentication.Count: > 0 } ||
            evidence.Authentication.Any(a => a.Outcome != AuthenticationOutcome.NoResult))
        {
            return null;
        }

        string? scheme = evidence.Authorization?.PolicySchemes.FirstOrDefault() ?? evidence.Authentication[0].Scheme;
        return Explanation.Create(
            Confidence.Likely,
            Of("An Authorization header was sent, but scheme {0} did not read it", Name(scheme)),
            "Check that it starts with 'Bearer ' and has a token after it");
    }
}

internal sealed class WrongSchemeRule() : BuiltInRule("K401.8", Producer.Authorization, specificity: 200)
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        AuthenticationFact? signedIn = evidence.Authentication
            .FirstOrDefault(a => a is { IsDefault: true, Outcome: AuthenticationOutcome.Succeeded });
        if (signedIn is null || evidence.Authorization is not { Challenged: true, PolicySchemes: { Count: > 0 } required } ||
            !required.All(scheme => evidence.Authentication
                .Any(a => a.Scheme == scheme && a is { IsDefault: false, Outcome: AuthenticationOutcome.NoResult })))
        {
            return null;
        }

        return Explanation.Create(
            Confidence.Certain,
            Of("You are signed in with {0}, but this endpoint accepts only {1}", Name(signedIn.Scheme), Name(string.Join(", ", required))),
            "Use the right scheme on the endpoint, or send that credential",
            """[Authorize(AuthenticationSchemes = "<scheme>")]""");
    }
}

internal sealed class AuthenticationNotRunRule() : BuiltInRule("K401.9", Producer.Authorization)
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        evidence is { Authorization: { Challenged: true, PolicySchemes.Count: 0 }, DefaultScheme: not null } &&
        !evidence.Authentication.Any(a => a.IsDefault)
            ? Explanation.Create(
                Confidence.Likely,
                "Permission was checked before sign-in ran",
                "Call UseAuthentication() before UseAuthorization()",
                """
                app.UseAuthentication();
                app.UseAuthorization();
                """)
            : null;
}

internal sealed class EndpointReturned401Rule() : BuiltInRule("K401.10", Producer.App | Producer.Authorization, RuleKind.Fallback)
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        evidence is { StatusCode: 401, EndpointRan: true, Authorization: null } &&
        evidence.Authentication.All(a => !evidence.Challenged || a.Outcome != AuthenticationOutcome.Failed)
            ? Explanation.Create(
                Confidence.Certain, Of("{0} returned 401 itself", Name(evidence.EndpointName)), "Look in that handler")
            : null;
}

/// <summary>A fallback, so that every rule of Kaaranam.JwtBearer comes first, also the one that is only Likely.</summary>
internal sealed class CredentialsRejectedRule() : BuiltInRule("K401.11", Producer.Authorization, RuleKind.Fallback)
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        if (!evidence.Challenged ||
            evidence.Authentication.FirstOrDefault(a => a.Outcome == AuthenticationOutcome.Failed) is not { Failure: { } failure } failed)
        {
            return null;
        }

        return Explanation.Create(
            Confidence.Certain,
            Of("Scheme {0} rejected the credentials: {1}", Name(failed.Scheme), Message(failure)),
            "Check the credentials. For JWT, add the package Acanthus.Kaaranam.JwtBearer for a full explanation");
    }
}
