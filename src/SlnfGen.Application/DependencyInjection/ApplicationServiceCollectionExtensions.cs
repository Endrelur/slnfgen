using Microsoft.Extensions.DependencyInjection;
using SlnfGen.Application.Diff;
using SlnfGen.Application.Generate;
using SlnfGen.Application.Selection;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Generate;

namespace SlnfGen.Application.DependencyInjection;

/// <summary>
/// Registers the application layer with a service collection, so that the composition root can resolve its use cases
/// and pure logic through their contracts.
/// </summary>
public static class ApplicationServiceCollectionExtensions
{
    /// <summary>
    /// Registers every application service under its contract. Use cases are transient; pure logic is a singleton.
    /// </summary>
    /// <param name="services">The collection to add the registrations to.</param>
    /// <returns>The same collection, for chaining.</returns>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddTransient<IGenerateFiltersUseCase, GenerateFiltersUseCase>();
        services.AddSingleton<ISelectionResolver, SelectionResolver>();
        services.AddSingleton<IFilterDiffer, FilterDiffer>();
        return services;
    }
}
