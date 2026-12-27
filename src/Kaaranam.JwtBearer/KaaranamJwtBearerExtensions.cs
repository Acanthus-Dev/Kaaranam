using Kaaranam;
using Kaaranam.JwtBearer;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Adds JWT explanations to Kaaranam.</summary>
public static class KaaranamJwtBearerExtensions
{
    /// <summary>
    /// Explains rejected JWTs: expired, wrong audience, wrong issuer or a signature problem. Use it with <c>AddKaaranam</c>.
    /// </summary>
    /// <param name="services">The app's services.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddKaaranamJwtBearer(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddEnumerable(
        [
            ServiceDescriptor.Singleton<IResponseRule, TokenLifetimeRule>(),
            ServiceDescriptor.Singleton<IResponseRule, TokenAudienceRule>(),
            ServiceDescriptor.Singleton<IResponseRule, TokenIssuerRule>(),
            ServiceDescriptor.Singleton<IResponseRule, TokenSignatureRule>(),
            ServiceDescriptor.Singleton<IResponseRule, IdentityProviderRule>(),
        ]);
        return services;
    }
}
