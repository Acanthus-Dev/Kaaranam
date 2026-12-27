using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Kaaranam.Hosting;

/// <summary>Wraps a service that the app has already registered.</summary>
internal static class ServiceDecorator
{
    /// <summary>
    /// Does nothing if the service is not registered or already wrapped. The original registration moves under a private
    /// key, so the container still creates and disposes it with its own implementation and lifetime.
    /// </summary>
    public static void TryDecorate<TService, TDecorator>(IServiceCollection services)
        where TService : class
        where TDecorator : class, TService
    {
        int index = -1;
        for (int i = services.Count - 1; i >= 0; i--)
        {
            if (services[i] is { IsKeyedService: false } descriptor && descriptor.ServiceType == typeof(TService))
            {
                index = i;
                break;
            }
        }

        if (index < 0 || services[index] is DecoratedDescriptor)
        {
            return;
        }

        ServiceDescriptor original = services[index];
        var key = new object();
        services.Add(
            original.ImplementationInstance is { } instance ? new ServiceDescriptor(typeof(TService), key, instance) :
            original.ImplementationFactory is { } factory ?
                new ServiceDescriptor(typeof(TService), key, (provider, _) => factory(provider), original.Lifetime) :
            new ServiceDescriptor(typeof(TService), key, original.ImplementationType!, original.Lifetime));

        services[index] = new DecoratedDescriptor(
            typeof(TService),
            provider => ActivatorUtilities.CreateInstance<TDecorator>(provider, provider.GetRequiredKeyedService<TService>(key)),
            original.Lifetime);
    }

    private sealed class DecoratedDescriptor(Type service, Func<IServiceProvider, object> factory, ServiceLifetime lifetime)
        : ServiceDescriptor(service, factory, lifetime);
}
