using Microsoft.Extensions.DependencyInjection;
using SlnfGen.Application.DependencyInjection;
using SlnfGen.Infrastructure.DependencyInjection;

namespace SlnfGen.Cli.Composition;

/// <summary>
/// Registers the whole application in the order the program needs: the application layer, the infrastructure adapters,
/// then the command line. The program and the end-to-end tests use this one method, so both run the same composition.
/// </summary>
internal static class SlnfGenServiceCollectionExtensions
{
    /// <summary>
    /// Registers the application, the infrastructure and the command line.
    /// </summary>
    /// <param name="services">The collection to add the registrations to.</param>
    /// <returns>The same collection, for chaining.</returns>
    public static IServiceCollection AddSlnfGen(this IServiceCollection services)
    {
        services.AddApplication();
        services.AddInfrastructure();
        return services.AddCli();
    }
}
