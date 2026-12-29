using System.Security.Claims;
using System.Security.Cryptography;
using Kaaranam.TestApp;
using Kaaranam.Tests.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Kaaranam.Tests;

/// <summary>Real signed tokens and the real AddJwtBearer.</summary>
public class JwtTests
{
    private const string Issuer = "https://issuer.example";
    private const string Audience = "orders-api";

    private static readonly SymmetricSecurityKey _key = new(RandomNumberGenerator.GetBytes(32)) { KeyId = "k1" };

    private static string Token(
        string issuer = Issuer, string audience = Audience, SecurityKey? key = null, int fromMinutes = -10, int toMinutes = 10) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Subject = new ClaimsIdentity([new Claim("sub", "alice"), new Claim("role", "Manager")]),
            IssuedAt = DateTime.UtcNow.AddMinutes(fromMinutes),
            NotBefore = DateTime.UtcNow.AddMinutes(fromMinutes),
            Expires = DateTime.UtcNow.AddMinutes(toMinutes),
            SigningCredentials = new SigningCredentials(key ?? _key, SecurityAlgorithms.HmacSha256),
        });

    private static Task<RunningApp> StartAsync(
        Setup setup = Setup.A, bool withPackage = true, bool withAuthority = false, MaskingLevel level = MaskingLevel.Off) =>
        RunningApp.StartAsync(new TestAppSettings
        {
            Setup = setup,
            Options = o =>
            {
                o.Masking.Level = level;
                o.Output.RepeatWindow = TimeSpan.Zero;
                o.Output.ResponseHeader = true;
                o.Output.ResponseBody = true;
            },
            Services = b =>
            {
                b.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
                {
                    if (withAuthority)
                    {
                        // Nothing listens here.
                        o.Authority = "http://127.0.0.1:9";
                        o.RequireHttpsMetadata = false;
                        o.Audience = Audience;
                        return;
                    }

                    o.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidIssuer = Issuer,
                        ValidAudience = Audience,
                        IssuerSigningKey = _key,
                        ClockSkew = TimeSpan.Zero,
                    };
                });
                if (withPackage)
                {
                    b.Services.AddKaaranamJwtBearer();
                }
            },
        });

    private static void CheckNoToken(RunningApp app, Reply reply, string token)
    {
        string payload = token.Split('.')[1];
        string output = string.Join('\n', app.Logs.Kaaranam.Select(e => e.Message + string.Join('|', e.Values.Values))) +
            reply.Body + reply.Header;
        Assert.DoesNotContain(payload, output);
        Assert.DoesNotContain(token.Split('.')[2], output);
    }

    public static TheoryData<string, string, Setup> Failures()
    {
        var data = new TheoryData<string, string, Setup>();
        foreach (Setup setup in Enum.GetValues<Setup>())
        {
            data.Add("expired", "K401.3", setup);
            data.Add("early", "K401.3", setup);
            data.Add("audience", "K401.4", setup);
            data.Add("issuer", "K401.5", setup);
            data.Add("signature", "K401.6", setup);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task Rejected_token_is_explained(string problem, string rule, Setup setup)
    {
        string token = problem switch
        {
            "expired" => Token(fromMinutes: -20, toMinutes: -5),
            "early" => Token(fromMinutes: 5, toMinutes: 20),
            "audience" => Token(audience: "billing-api"),
            "issuer" => Token(issuer: "https://other.example"),
            _ => Token(key: new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32)) { KeyId = "k1" }),
        };
        await using RunningApp withPackage = await StartAsync(setup);
        await using RunningApp without = await StartAsync(setup, withPackage: false);

        Reply explained = await withPackage.GetAsync("/secure", r => r.Header("Authorization", "Bearer " + token));
        Reply general = await without.GetAsync("/secure", r => r.Header("Authorization", "Bearer " + token));

        Assert.Equal(rule, explained.Rule);
        Assert.Equal("Certain", explained.Confidence);
        Assert.Equal("K401.11", general.Rule);
        CheckNoToken(withPackage, explained, token);
        CheckNoToken(without, general, token);
        switch (problem)
        {
            case "audience":
                Assert.Equal("The token is for another audience; this app accepts orders-api", explained.Why);
                break;
            case "issuer":
                Assert.Equal("The token was issued by https://other.example; this app accepts https://issuer.example", explained.Why);
                break;
        }
    }

    [Fact]
    public async Task Audience_is_hidden_in_strict()
    {
        await using RunningApp app = await StartAsync(level: MaskingLevel.Strict);

        Reply reply = await app.GetAsync("/secure", r => r.Header("Authorization", "Bearer " + Token(audience: "billing-api")));

        Assert.Equal("The token is for another audience", reply.Why);
        Assert.DoesNotContain("billing-api", reply.Body);
    }

    /// <summary>The library fills these in when the app asks for it, and older versions always do.</summary>
    [Fact]
    public void Audience_is_shown_when_the_library_gives_it()
    {
        using ServiceProvider services = new ServiceCollection().BuildServiceProvider();
        var evidence = new ResponseEvidence
        {
            StatusCode = 401,
            AuthenticationChallenged = true,
            Authentication =
            [
                new Evidence.AuthenticationFact("Bearer", true, Evidence.AuthenticationOutcome.Failed)
                {
                    Failure = new AggregateException(
                        new InvalidOperationException(), new SecurityTokenInvalidAudienceException { InvalidAudience = "billing-api" }),
                },
            ],
        };

        Explanation? explanation = new JwtBearer.TokenAudienceRule(services).Explain(evidence);

        Assert.Equal("The token is for {0}; this app accepts {1}", explanation!.WhyText.Format);
        Assert.Equal("billing-api", explanation.WhyText.Values[0].Text);
    }

    [Fact]
    public async Task Identity_provider_that_cannot_be_reached_is_K401_7()
    {
        await using RunningApp app = await StartAsync(withAuthority: true);

        Reply reply = await app.GetAsync("/secure", r => r.Header("Authorization", "Bearer " + Token()));

        Assert.Equal("K401.7", reply.Rule);
        Assert.Equal("Likely", reply.Confidence);
    }

    [Fact]
    public async Task Valid_token_gives_no_output()
    {
        await using RunningApp app = await StartAsync();

        // JwtBearer maps "role" to the long URI, which is also its role claim type, so the policy is met.
        Reply allowed = await app.GetAsync("/manager", r => r.Header("Authorization", "Bearer " + Token()));

        Assert.Empty(allowed.Explanations);
    }

    [Theory]
    [InlineData("Bearer", "K401.2")]
    [InlineData("Bearer not-a-token", "K401.11")]
    public async Task Text_that_is_not_a_token(string header, string rule)
    {
        await using RunningApp app = await StartAsync();

        Reply reply = await app.GetAsync("/secure", r => r.Header("Authorization", header));

        Assert.Equal(rule, reply.Rule);
    }

    [Theory]
    [InlineData("Bearer", null, "NoResult")]
    [InlineData("Bearer", "abc.def", "Failed")]
    [InlineData("Basic", null, "NoResult")]
    [InlineData("ApiKey", null, "NoResult")]
    [InlineData("Token", null, "NoResult")]
    public async Task Evidence_shows_the_sign_in_result_of_every_scheme(string scheme, string? token, string result)
    {
        foreach (MaskingLevel level in Enum.GetValues<MaskingLevel>())
        {
            await using RunningApp app = await RunningApp.StartAsync(new TestAppSettings
            {
                Options = o =>
                {
                    o.Masking.Level = level;
                    o.DisabledRules.Add("KAPP.1");
                },
                Services = b => b.Services.AddAuthentication(scheme).AddJwtBearer(scheme, _ => { }),
            });

            Reply reply = await app.GetAsync("/status/418", r =>
            {
                if (token is not null)
                {
                    r.Header("Authorization", "Bearer " + token);
                }
            });

            Assert.Equal("KNONE", reply.Rule);
            Assert.Contains($"authentication: {result} ({scheme})", reply.Entry.Message);
            Assert.DoesNotContain("abc.def", reply.Entry.Message);
        }
    }
}
