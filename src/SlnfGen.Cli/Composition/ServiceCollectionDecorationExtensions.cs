using Microsoft.Extensions.DependencyInjection;

namespace SlnfGen.Cli.Composition;

/// <summary>
/// Adds decorators to a registration that already exists, so that cross-cutting behaviour such as timing wraps a
/// service without the code that registered it changing.
/// </summary>
internal static class ServiceCollectionDecorationExtensions
{
    /// <summary>
    /// Replaces the last registration of a service with a decorator that wraps the previous registration. The
    /// decorator keeps the lifetime and the position of the registration it replaces. When the service has no
    /// registration, or its registration cannot be wrapped, the collection is returned unchanged.
    /// </summary>
    /// <typeparam name="TService">The service that the decorator wraps.</typeparam>
    /// <typeparam name="TDecorator">The decorator. Its constructor takes the wrapped service as a parameter.</typeparam>
    /// <param name="services">The collection that holds the registrations.</param>
    /// <returns>The same collection, for chaining.</returns>
    public static IServiceCollection Decorate<TService, TDecorator>(this IServiceCollection services)
        where TService : class
        where TDecorator : class, TService
    {
        int registrationIndex = IndexOfLastRegistration(services, typeof(TService));
        if (registrationIndex < 0)
        {
            return services;
        }

        ServiceDescriptor previous = services[registrationIndex];
        Func<IServiceProvider, TService>? createInner = CreateInnerFactory<TService>(previous);
        if (createInner is null)
        {
            return services;
        }

        services[registrationIndex] = ServiceDescriptor.Describe(
            serviceType: typeof(TService),
            implementationFactory: provider => ActivatorUtilities.CreateInstance<TDecorator>(provider, createInner(provider)),
            lifetime: previous.Lifetime);
        return services;
    }

    private static int IndexOfLastRegistration(IServiceCollection services, Type serviceType)
    {
        for (int index = services.Count - 1; index >= 0; index--)
        {
            if (services[index].ServiceType == serviceType)
            {
                return index;
            }
        }

        return -1;
    }

    private static Func<IServiceProvider, TService>? CreateInnerFactory<TService>(ServiceDescriptor previous)
        where TService : class
    {
        if (previous.ServiceKey is not null)
        {
            return null;
        }

        if (previous.ImplementationInstance is TService instance)
        {
            return _ => instance;
        }

        if (previous.ImplementationFactory is not null)
        {
            return provider => (TService)previous.ImplementationFactory(provider);
        }

        if (previous.ImplementationType is Type implementationType)
        {
            return provider => (TService)ActivatorUtilities.CreateInstance(provider, implementationType);
        }

        return null;
    }
}
