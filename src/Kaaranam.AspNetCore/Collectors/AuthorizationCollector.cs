using System.Security.Claims;
using Kaaranam.Evidence;
using Kaaranam.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;

namespace Kaaranam.Collectors;

/// <summary>Records why authorization refused a request, then lets the app's handler respond.</summary>
internal sealed class AuthorizationCollector(IAuthorizationMiddlewareResultHandler inner)
    : IAuthorizationMiddlewareResultHandler, IEvidenceDecorator
{
    public Task HandleAsync(
        RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (!authorizeResult.Succeeded && RequestState.From(context) is { } request)
        {
            request.Record("authorization", evidence =>
                evidence.AddAuthorization(CreateFact(context.User, policy, authorizeResult)));
        }

        return inner.HandleAsync(next, context, policy, authorizeResult);
    }

    private static AuthorizationFact CreateFact(ClaimsPrincipal user, AuthorizationPolicy policy, PolicyAuthorizationResult result)
    {
        var failedSet = new HashSet<IAuthorizationRequirement>(result.AuthorizationFailure?.FailedRequirements ?? []);
        List<IAuthorizationRequirement> failed =
        [
            .. policy.Requirements.Where(failedSet.Contains),
            .. failedSet.Where(r => !policy.Requirements.Contains(r)),
        ];

        (string? claim, string? roleType) = FindMisplacedRole(user, failed.OfType<RolesAuthorizationRequirement>().FirstOrDefault());
        return new AuthorizationFact(result.Challenged, result.Forbidden)
        {
            PolicySchemes = policy.AuthenticationSchemes,
            FailedRequirements = failed,
            Reasons =
            [
                .. (result.AuthorizationFailure?.FailureReasons ?? [])
                    .Select(r => new FailureReason(r.Message, r.Handler?.GetType().Name)),
            ],
            RoleFoundInClaim = claim,
            RoleClaimType = roleType,
        };
    }

    /// <summary>Finds an accepted role in a claim that the app does not read roles from.</summary>
    private static (string? Claim, string? RoleClaimType) FindMisplacedRole(ClaimsPrincipal user, RolesAuthorizationRequirement? requirement)
    {
        if (requirement is null)
        {
            return default;
        }

        foreach (ClaimsIdentity identity in user.Identities)
        {
            foreach (Claim claim in identity.Claims)
            {
                if ((claim.Type is ClaimTypes.Role || claim.Type.Equals("role", StringComparison.OrdinalIgnoreCase) ||
                        claim.Type.Equals("roles", StringComparison.OrdinalIgnoreCase)) &&
                    !claim.Type.Equals(identity.RoleClaimType, StringComparison.OrdinalIgnoreCase) &&
                    requirement.AllowedRoles.Contains(claim.Value, StringComparer.Ordinal))
                {
                    return (claim.Type, identity.RoleClaimType);
                }
            }
        }

        return default;
    }
}
