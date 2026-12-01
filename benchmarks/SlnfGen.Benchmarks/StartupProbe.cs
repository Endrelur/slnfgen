using Microsoft.Extensions.DependencyInjection;
using SlnfGen.Cli.Composition;
using Spectre.Console;
using Spectre.Console.Cli;

namespace SlnfGen.Benchmarks;

/// <summary>
/// Times the start of the command line in one fresh process: the console profile, the service registrations, the command
/// application, and the dispatch of <c>--version</c>.
/// </summary>
internal static class StartupProbe
{
    /// <summary>
    /// Runs the start-up steps in the order the program runs them and prints the time of each.
    /// </summary>
    public static void Run()
    {
        var clock = new PhaseClock();
        ConsoleProfile.Prepare(AnsiConsole.Console);
        clock.Mark("console profile");
        var services = new ServiceCollection();
        services.AddSlnfGen();
        clock.Mark("register services");
        CommandApp app = CommandAppFactory.Create(services);
        clock.Mark("create command app");
        _ = app.Run(["--version"]);
        clock.Mark("run --version");
    }
}
