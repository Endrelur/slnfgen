using Microsoft.Extensions.DependencyInjection;
using SlnfGen.Application.Diff;
using SlnfGen.Application.Doctor;
using SlnfGen.Application.Generate;
using SlnfGen.Application.Init;
using SlnfGen.Application.Selection;
using SlnfGen.Application.Update;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Generate;
using SlnfGen.Contracts.Init;
using SlnfGen.Contracts.Update;

namespace SlnfGen.Application.DependencyInjection;

/// <summary>
/// Registers the application layer with a service collection, so that the composition root can resolve its use cases
/// and pure logic through their contracts.
/// </summary>
public static class ApplicationServiceCollectionExtensions
{
    /// <summary>
    /// Registers every application service under its contract. Use cases are transient; pure logic and checks are
    /// singletons. Doctor checks are registered in the order doctor reports them.
    /// </summary>
    /// <param name="services">The collection to add the registrations to.</param>
    /// <returns>The same collection, for chaining.</returns>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddTransient<IGenerateFiltersUseCase, GenerateFiltersUseCase>();
        services.AddTransient<IDoctorUseCase, DoctorUseCase>();
        services.AddTransient<IInitConfigUseCase, InitConfigUseCase>();
        services.AddTransient<IUpdateUseCase, UpdateUseCase>();
        services.AddSingleton<ISelectionResolver, SelectionResolver>();
        services.AddSingleton<IFilterDiffer, FilterDiffer>();
        services.AddSingleton<IDoctorCheck, EnvironmentCheck>();
        services.AddSingleton<IDoctorCheck, ConfigCheck>();
        services.AddSingleton<IDoctorCheck, SolutionCheck>();
        services.AddSingleton<IDoctorCheck, ProjectFilesExistCheck>();
        services.AddSingleton<IDoctorCheck, GraphCheck>();
        services.AddSingleton<IDoctorCheck, FilterPatternsCheck>();
        services.AddSingleton<IDoctorCheck, ExclusionImpactCheck>();
        services.AddSingleton<IDoctorCheck, OutputDirectoryCheck>();
        services.AddSingleton<IDoctorCheck, StaleFilterCheck>();
        return services;
    }
}
