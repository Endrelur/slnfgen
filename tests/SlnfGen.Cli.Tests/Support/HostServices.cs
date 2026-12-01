using Microsoft.Extensions.DependencyInjection;
using SlnfGen.Cli.Composition;
using SlnfGen.Cli.Host;
using Spectre.Console;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Registers the test doubles of the process-level services: the console the commands print to, the raw output, and the
/// environment facts. Each test host uses this, so that every host replaces the same services.
/// </summary>
internal static class HostServices
{
    /// <summary>
    /// Registers the use case substitutes so that the commands receive them.
    /// </summary>
    /// <param name="services">The collection to register them in.</param>
    /// <param name="substitutes">The substitutes to register.</param>
    public static void RegisterSubstitutes(IServiceCollection services, UseCaseSubstitutes substitutes)
    {
        services.AddSingleton(substitutes.Generate.Instance);
        services.AddSingleton(substitutes.Doctor.Instance);
        services.AddSingleton(substitutes.Init.Instance);
        services.AddSingleton(substitutes.Schema.Instance);
        services.AddSingleton(substitutes.Update.Instance);
    }

    /// <summary>
    /// Registers the console, raw output and environment doubles, replacing the process-level defaults.
    /// </summary>
    /// <param name="services">The collection to register them in.</param>
    /// <param name="console">The console that commands print to.</param>
    /// <param name="rawOutput">The raw output that JSON and schema commands write to.</param>
    /// <param name="environment">The environment facts that commands read.</param>
    public static void Register(
        IServiceCollection services,
        IAnsiConsole console,
        RawOutputCapture rawOutput,
        FakeCliEnvironment environment)
    {
        services.AddSingleton(console);
        services.AddSingleton<IRawOutput>(rawOutput);
        services.AddSingleton<ICliEnvironment>(environment);
    }

    /// <summary>
    /// Registers the services of the application for a host: the real application, or the substitutes with the Cli layer.
    /// </summary>
    /// <param name="services">The collection to register them in.</param>
    /// <param name="useRealUseCases">True to register the real application and infrastructure.</param>
    /// <param name="substitutes">The substitutes to register when the real use cases are not used.</param>
    public static void Populate(IServiceCollection services, bool useRealUseCases, UseCaseSubstitutes substitutes)
    {
        if (useRealUseCases)
        {
            services.AddSlnfGen();
            return;
        }

        RegisterSubstitutes(services, substitutes);
        services.AddCli();
    }
}
