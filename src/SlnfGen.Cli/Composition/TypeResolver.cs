using Microsoft.Extensions.DependencyInjection;
using Spectre.Console.Cli;

namespace SlnfGen.Cli.Composition;

/// <summary>
/// Resolves commands and their dependencies from the built container, and disposes the container when the application
/// finishes.
/// </summary>
internal sealed class TypeResolver(ServiceProvider provider) : ITypeResolver, IDisposable
{
    /// <summary>
    /// Resolves a service from the container.
    /// </summary>
    /// <param name="type">The service type, or null.</param>
    /// <returns>The service, or null when the type is null or not registered.</returns>
    public object? Resolve(Type? type)
    {
        if (type is null)
        {
            return null;
        }

        return provider.GetService(type);
    }

    /// <summary>
    /// Disposes the container and every disposable service it created.
    /// </summary>
    public void Dispose()
    {
        provider.Dispose();
    }
}
