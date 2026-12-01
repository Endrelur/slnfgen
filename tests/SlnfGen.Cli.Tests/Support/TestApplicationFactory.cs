using Microsoft.Extensions.DependencyInjection;
using SlnfGen.Cli.Composition;
using Spectre.Console.Cli;
using Spectre.Console.Testing;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Builds the command application that a test host runs, the same way the program builds it.
/// </summary>
internal static class TestApplicationFactory
{
    /// <summary>
    /// Creates the command application over the services, with the console and the settings recorder of the host.
    /// </summary>
    /// <param name="services">The collection that holds the registrations.</param>
    /// <param name="console">The console the application prints to.</param>
    /// <param name="recorder">The recorder that keeps the parsed settings.</param>
    /// <returns>The application, ready to run.</returns>
    public static CommandApp Create(IServiceCollection services, TestConsole console, SettingsRecorder recorder)
    {
        var app = new CommandApp(new TypeRegistrar(services));
        app.Configure(configurator =>
        {
            configurator.Settings.Console = new ForwardingConsole(console);
            configurator.SetInterceptor(recorder);
            CommandAppFactory.ConfigureApplication(configurator);
        });
        return app;
    }
}
