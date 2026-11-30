using SlnfGen.Cli.Composition;
using Spectre.Console.Cli;

namespace SlnfGen.Cli;

/// <summary>
/// Starts the slnfgen command line tool.
/// </summary>
internal static class Program
{
    internal static int Main(string[] args)
    {
        var app = new CommandApp();
        app.Configure(CommandAppFactory.ConfigureApplication);
        int exitCode = app.Run(args);
        return exitCode;
    }
}
