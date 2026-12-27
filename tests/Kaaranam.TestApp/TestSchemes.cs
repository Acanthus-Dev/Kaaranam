using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace Kaaranam.TestApp;

/// <summary>
/// A stand-in for a real scheme. "Test reject" is refused with an exception; "Test name=alice;role=Admin" signs in with
/// those claims. Roles are read from the claim "app-role".
/// </summary>
public sealed class TestSchemeHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string Default = "Test";
    public const string Other = "Other";
    public const string RoleClaim = "app-role";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string header = Scheme.Name == Default ? Request.Headers.Authorization.ToString() : Request.Headers["X-Other"].ToString();
        if (!header.StartsWith("Test ", StringComparison.Ordinal))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        string credentials = header["Test ".Length..];
        if (credentials.StartsWith("reject", StringComparison.Ordinal))
        {
            // Real handlers put the whole token in some messages.
            return Task.FromResult(AuthenticateResult.Fail(new InvalidOperationException("Signature check failed for: " + credentials)));
        }

        IEnumerable<Claim> claims = credentials.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2)).Select(pair => new Claim(pair[0], pair[1]));
        var identity = new ClaimsIdentity(claims, Scheme.Name, "name", RoleClaim);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
    }
}

public sealed class MinimumAgeRequirement : IAuthorizationRequirement;

public sealed class MinimumAgeHandler : AuthorizationHandler<MinimumAgeRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, MinimumAgeRequirement requirement)
    {
        if (context.User.HasClaim("fail", "reason"))
        {
            context.Fail(new AuthorizationFailureReason(this, "The user is too young"));
        }

        return Task.CompletedTask;
    }
}
