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

/// <summary>Matches a token exception by type. The messages are never used, because they can contain the token.</summary>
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

    protected static MaskedText Mismatch(string format, string? actual, string expected, string whenHidden) =>
        Of(format, Config(string.IsNullOrEmpty(actual) ? "(none)" : actual), Config(expected)).IfHidden(whenHidden);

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
        return Explanation.Create(
            Confidence.Certain,
            Mismatch("The token is for {0}; this app accepts {1}", found.Failure.InvalidAudience, expected, "The token is for another audience"),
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
        if (Find<SecurityTokenInvalidIssuerException>(evidence) is not { } found)
        {
            return null;
        }

        JwtBearerOptions? options = OptionsFor(services, found.Scheme);
        string expected = Join(
            options?.TokenValidationParameters.ValidIssuer, options?.TokenValidationParameters.ValidIssuers, options?.Authority);
        return Explanation.Create(
            Confidence.Certain,
            Mismatch(
                "The token was issued by {0}; this app accepts {1}", found.Failure.InvalidIssuer, expected,
                "The token was issued by an issuer that this app does not accept"),
            "Correct Authority or ValidIssuer",
            """
            .AddJwtBearer(o =>
                o.Authority = "https://<your-issuer>");
            """);
    }
}

/// <summary>Less specific than K401.7: without the provider's settings there are no keys, so this fails as well.</summary>
internal sealed class TokenSignatureRule() : TokenRule("K401.6", specificity: 150)
{
    public override Explanation? Explain(ResponseEvidence evidence) =>
        Find<SecurityTokenInvalidSignatureException>(evidence) is not null && !IdentityProviderRule.Matches(evidence)
            ? Explanation.Create(
                Confidence.Certain,
                "The token's signature could not be verified",
                "Check that Authority or the signing key matches the issuer")
            : null;
}

internal sealed class IdentityProviderRule() : TokenRule("K401.7")
{
    public static bool Matches(ResponseEvidence evidence) =>
        evidence.Challenged && evidence.Authentication.Any(a =>
            ExceptionChain.All(a.Failure).Any(e => e.Message.Contains(FrameworkContracts.IdentityProviderSettingsFailure, StringComparison.Ordinal)));

    public override Explanation? Explain(ResponseEvidence evidence) =>
        Matches(evidence)
            ? Explanation.Create(
                Confidence.Likely,
                "The app could not load the identity provider's settings",
                "Check the authority address and the server's network access")
            : null;
}
