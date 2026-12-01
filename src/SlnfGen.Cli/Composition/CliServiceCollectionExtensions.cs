using Microsoft.Extensions.DependencyInjection;
using SlnfGen.Cli.Commands.Shared;
using SlnfGen.Cli.Host;
using SlnfGen.Cli.Progress;
using SlnfGen.Cli.Rendering.Doctor;
using SlnfGen.Cli.Rendering.Failure;
using SlnfGen.Cli.Rendering.Generate;
using SlnfGen.Cli.Rendering.Init;
using SlnfGen.Cli.Rendering.Update;
using SlnfGen.Cli.Timing;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Generate;
using SlnfGen.Contracts.Progress;
using Spectre.Console;

namespace SlnfGen.Cli.Composition;

/// <summary>
/// Registers the parts of the command line that belong to the Cli layer: the console and environment, the progress display,
/// the renderers, and the timing decorators that wrap the use cases. Application and infrastructure registrations must come
/// first, because the decorators wrap the registrations that already exist.
/// </summary>
internal static class CliServiceCollectionExtensions
{
    /// <summary>
    /// Registers the Cli layer's services and wraps the generate and doctor use cases with their timing decorators.
    /// </summary>
    /// <param name="services">The collection to add the registrations to.</param>
    /// <returns>The same collection, for chaining.</returns>
    public static IServiceCollection AddCli(this IServiceCollection services)
    {
        services.AddSingleton<IAnsiConsole>(_ => ConsoleProfile.Prepare(AnsiConsole.Console));
        services.AddSingleton<IRawOutput, SystemRawOutput>();
        services.AddSingleton<ICliEnvironment, ProcessEnvironment>();
        services.AddSingleton<IConsoleCapabilities, ConsoleCapabilities>();
        AddTiming(services);
        AddProgress(services);
        AddRenderers(services);
        services.Decorate<IGenerateFiltersUseCase, TimedGenerateFiltersUseCase>();
        services.Decorate<IDoctorUseCase, TimedDoctorUseCase>();
        return services;
    }

    private static void AddTiming(IServiceCollection services)
    {
        var timings = new RunTimings();
        services.AddSingleton<IRunTimings>(timings);
        services.AddSingleton<IRunTimingRecorder>(timings);
    }

    private static void AddProgress(IServiceCollection services)
    {
        var switchableReporter = new SwitchableProgressReporter();
        services.AddSingleton<IProgressReporter>(switchableReporter);
        services.AddSingleton<ISwitchableProgressReporter>(switchableReporter);
        services.AddSingleton<IProgressSession, ProgressSession>();
        services.AddSingleton<ICommandRuntime, CommandRuntime>();
    }

    private static void AddRenderers(IServiceCollection services)
    {
        services.AddSingleton<IGenerateReportRenderer, TextGenerateReportRenderer>();
        services.AddSingleton<IGenerateReportRenderer, JsonGenerateReportRenderer>();
        services.AddSingleton<IDoctorReportRenderer, TextDoctorReportRenderer>();
        services.AddSingleton<IDoctorReportRenderer, JsonDoctorReportRenderer>();
        services.AddSingleton<IInitReportRenderer, TextInitReportRenderer>();
        services.AddSingleton<IInitReportRenderer, JsonInitReportRenderer>();
        services.AddSingleton<IUpdateReportRenderer, TextUpdateReportRenderer>();
        services.AddSingleton<IUpdateReportRenderer, JsonUpdateReportRenderer>();
        services.AddSingleton<IFailureRenderer, TextFailureRenderer>();
        services.AddSingleton<IFailureRenderer, JsonFailureRenderer>();
    }
}
