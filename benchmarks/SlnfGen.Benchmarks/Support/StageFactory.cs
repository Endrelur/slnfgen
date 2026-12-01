using Microsoft.Extensions.DependencyInjection;
using SlnfGen.Application.DependencyInjection;
using SlnfGen.Contracts.Filters;

namespace SlnfGen.Benchmarks.Support;

/// <summary>
/// Creates the selection resolver the way the composition registers it, so that a probe does not repeat the registration.
/// </summary>
internal static class StageFactory
{
    /// <summary>
    /// Resolves the selection resolver from a container that holds only the application registrations.
    /// </summary>
    /// <returns>The resolver.</returns>
    public static ISelectionResolver CreateSelectionResolver()
    {
        return new ServiceCollection().AddApplication().BuildServiceProvider().GetRequiredService<ISelectionResolver>();
    }
}
