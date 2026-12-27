using System.Globalization;
using Kaaranam.Engine;
using Kaaranam.Evidence;
using Kaaranam.Masking;
using Kaaranam.Rules;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using static Kaaranam.Masking.MaskedText;
using static Kaaranam.Masking.MaskedValue;

namespace Kaaranam.JwtBearer;

/// <summary>Matches a token exception by type. The messages are never shown, because they can contain the token.</summary>
internal abstract class TokenRule(string id, int specificity = 200) : BuiltInRule(id, Producer.Authorization, specificity: specificity)
{
    protected static (T Failure, string? Scheme)? Find<T>(ResponseEvidence evidence)
        where T : Exception
    {
        if (!evidence.Challenged)
        {
            return null;
        }

        foreach (AuthenticationFact fact in evidence.Authentication)
        {
            // Several handlers may fail at once, so look inside aggregates too.
            if (ExceptionChain.All(fact.Failure).OfType<T>().FirstOrDefault() is { } failure)
            {
                return (failure, fact.Scheme);
            }
        }

        return null;
    }

    /// <summary>The scheme's options are in memory; reading them does no I/O.</summary>
    protected static JwtBearerOptions? OptionsFor(IServiceProvider services, string? scheme) =>
        scheme is null ? null : services.GetService<IOptionsMonitor<JwtBearerOptions>>()?.Get(scheme);

    protected static string Join(string? single, IEnumerable<string>? many, string? fallback)
    {
        string[] all = [.. new[] { single }.Concat(many ?? []).OfType<string>().Where(v => v.Length > 0).Distinct(StringComparer.Ordinal)];
        return all.Length > 0 ? string.Join(", ", all) : string.IsNullOrEmpty(fallback) ? "no configured value" : fallback;
    }
}

internal sealed class TokenLifetimeRule() : TokenRule("K401.3")
{
    private const string GetNewToken = "Get a new token. If the time looks right, check the server clock";

    public override Explanation? Explain(ResponseEvidence evidence)
    {
        if (Find<SecurityTokenExpiredException>(evidence) is { } expired)
        {
            return Create(Of("The token expired at {0}", Name(Format(expired.Failure.Expires))), GetNewToken);
        }

        if (Find<SecurityTokenNotYetValidException>(evidence) is { } early)
        {
            return Create(Of("The token is not valid before {0}", Name(Format(early.Failure.NotBefore))), GetNewToken);
        }

        if (Find<SecurityTokenNoExpirationException>(evidence) is not null)
        {
            return Create("The token has no expiry time, and this app requires one", "Request a token that has an exp claim");
        }

        return Find<SecurityTokenInvalidLifetimeException>(evidence) is not null
            ? Create("The token's lifetime is not valid", GetNewToken)
            : null;
    }

    private static Explanation Create(MaskedText why, string fix) => Explanation.Create(Confidence.Certain, why, fix);

    private static string Format(DateTime? time) =>
        time?.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture) ?? "an unknown time";
}

internal sealed class TokenAudienceRule(IServiceProvider services) : TokenRule("K401.4")
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        if (Find<SecurityTokenInvalidAudienceException>(evidence) is not { } found)
        {
            return null;
        }

        JwtBearerOptions? options = OptionsFor(services, found.Scheme);
        string expected = Join(
            options?.TokenValidationParameters.ValidAudience, options?.TokenValidationParameters.ValidAudiences, options?.Audience);
        const string other = "The token is for another audience";

        // Newer versions of the library leave InvalidAudience empty, unless the app switches it on.
        MaskedText why = string.IsNullOrEmpty(found.Failure.InvalidAudience)
            ? Of(other + "; this app accepts {0}", Config(expected)).IfHidden(other)
            : Of("The token is for {0}; this app accepts {1}", Config(found.Failure.InvalidAudience), Config(expected)).IfHidden(other);
        return Explanation.Create(
            Confidence.Certain,
            why,
            "Request a token for this API, or correct ValidAudience",
            """
            .AddJwtBearer(o =>
                o.TokenValidationParameters.ValidAudience = "<this-api>");
            """);
    }
}

internal sealed class TokenIssuerRule(IServiceProvider services) : TokenRule("K401.5")
{
    public override Explanation? Explain(ResponseEvidence evidence)
    {
        if (Find<SecurityTokenInvalidIssuerException>(evidence) is not { } found || IdentityProviderRule.Matches(evidence, services))
        {
            return null;
        }

        JwtBearerOptions? options = OptionsFor(services, found.Scheme);
        string expected = Join(
            options?.TokenValidationParameters.ValidIssuer, options?.TokenValidationParameters.ValidIssuers, options?.Authority);
        return Explanation.Create(
            Confidence.Certain,
            Of("The token was issued by {0}; this app accepts {1}", Config(found.Failure.InvalidIssuer ?? "(none)"), Config(expected))
                .IfHidden("The token was issued by an issuer that this app does not accept"),
            "Correct Authority or ValidIssuer",
            """
            .AddJwtBearer(o =>
                o.Authority = "https://<your-issuer>");
            """);
    }
}

internal sealed class TokenSignatureRule(IServiceProvider services) : TokenRule("K401.6")
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        Find<SecurityTokenInvalidSignatureException>(evidence) is not null && !IdentityProviderRule.Matches(evidence, services)
            ? Explanation.Create(
                Confidence.Certain,
                "The token's signature could not be verified",
                "Check that Authority or the signing key matches the issuer")
            : null;
}

internal sealed class IdentityProviderRule(IServiceProvider services) : TokenRule("K401.7")
{
    /// <summary>Without the provider's settings, the issuer and signature checks fail as well. This is the cause of both.</summary>
    public static bool Matches(ResponseEvidence evidence, IServiceProvider services) =>
        evidence.Challenged && evidence.Authentication.Any(a => ExceptionChain.All(a.Failure).Any(e =>
            Contains(e, FrameworkContracts.IdentityProviderSettingsFailure) ||
            ((Contains(e, FrameworkContracts.NoIssuerConfigured) || Contains(e, FrameworkContracts.NoKeysProvided)) &&
                OptionsFor(services, a.Scheme)?.ConfigurationManager is not null)));

    public override Explanation? Explain(ResponseEvidence evidence) =>
        Matches(evidence, services)
            ? Explanation.Create(
                Confidence.Likely,
                "The app could not load the identity provider's settings",
                "Check the authority address and the server's network access")
            : null;

    private static bool Contains(Exception exception, string code) => exception.Message.Contains(code, StringComparison.Ordinal);
}
