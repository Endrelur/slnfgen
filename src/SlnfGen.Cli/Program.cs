using Microsoft.Extensions.DependencyInjection;
using SlnfGen.Cli.Composition;
using Spectre.Console;
using Spectre.Console.Cli;

namespace SlnfGen.Cli;

/// <summary>
/// Starts the slnfgen command line tool. Ctrl+C cancels the run that is in progress, so that the use cases stop between
/// steps instead of the process dying mid-write.
/// </summary>
internal static class Program
{
    /// <summary>
    /// Runs the command line with the arguments the user gave.
    /// </summary>
    /// <param name="args">The command line arguments.</param>
    /// <returns>The exit code of the command.</returns>
    internal static async Task<int> Main(string[] args)
    {
        ConsoleProfile.Prepare(AnsiConsole.Console);
        var services = new ServiceCollection();
        services.AddSlnfGen();
        CommandApp app = CommandAppFactory.Create(services);

        using var cancellation = new CancellationTokenSource();
        ConsoleCancelEventHandler onCancelKeyPress = (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancellation.Cancel();
        };
        Console.CancelKeyPress += onCancelKeyPress;
        try
        {
            return await app.RunAsync(args, cancellation.Token).ConfigureAwait(false);
        }
        finally
        {
            Console.CancelKeyPress -= onCancelKeyPress;
        }
    }
}
