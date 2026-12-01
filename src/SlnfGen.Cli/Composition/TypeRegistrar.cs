using Microsoft.Extensions.DependencyInjection;
using Spectre.Console.Cli;

namespace SlnfGen.Cli.Composition;

/// <summary>
/// Adapts the command framework's registrar to a service collection, so that commands are created by the container and
/// receive their dependencies through their constructors.
/// </summary>
internal sealed class TypeRegistrar(IServiceCollection services) : ITypeRegistrar
{
    private static readonly ServiceProviderOptions ValidationOptions = new()
    {
        ValidateOnBuild = true,
        ValidateScopes = true,
    };

    /// <summary>
    /// Registers a service with an implementation that the container creates for each request.
    /// </summary>
    /// <param name="service">The service type that commands and settings ask for.</param>
    /// <param name="implementation">The type the container creates.</param>
    public void Register(Type service, Type implementation)
    {
        services.AddTransient(service, implementation);
    }

    /// <summary>
    /// Registers an existing instance that the container returns for the service.
    /// </summary>
    /// <param name="service">The service type that commands and settings ask for.</param>
    /// <param name="implementation">The instance to return.</param>
    public void RegisterInstance(Type service, object implementation)
    {
        services.AddSingleton(service, implementation);
    }

    /// <summary>
    /// Registers a factory that the container calls the first time a request is made for the service.
    /// </summary>
    /// <param name="service">The service type that commands and settings ask for.</param>
    /// <param name="factory">Creates the service.</param>
    public void RegisterLazy(Type service, Func<object> factory)
    {
        services.AddTransient(service, _ => factory());
    }

    /// <summary>
    /// Builds the container with validation on, so that a missing dependency fails when the application starts.
    /// </summary>
    /// <returns>A resolver over the built container. The caller disposes it.</returns>
    public ITypeResolver Build()
    {
        ServiceProvider provider = services.BuildServiceProvider(ValidationOptions);
        return new TypeResolver(provider);
    }
}
