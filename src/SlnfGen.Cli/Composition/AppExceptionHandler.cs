using SlnfGen.Cli.Commands.Shared;
using SlnfGen.Cli.Rendering.Text;
using Spectre.Console;
using Spectre.Console.Cli;

namespace SlnfGen.Cli.Composition;

/// <summary>
/// The last-resort handler for exceptions that escape the command framework. A command line the parser or the validation
/// rejects is shown with its message and exits with the invalid-argument code. Any other exception is an internal error: it
/// prints one line that names the problem, or one JSON error document when the run asked for JSON output, adds the exception
/// details only when the user asked for verbose text output, and returns the internal code.
/// </summary>
internal static class AppExceptionHandler
{
    /// <summary>
    /// Reports an exception that escaped a command and returns the exit code for it.
    /// </summary>
    /// <param name="exception">The exception that escaped.</param>
    /// <param name="resolver">Resolves the console and the verbosity, or null when the container was not built yet.</param>
    /// <param name="fallbackConsole">The console the application configured, used when the resolver cannot supply one.</param>
    /// <returns>The exit code.</returns>
    public static int Handle(Exception exception, ITypeResolver? resolver, IAnsiConsole? fallbackConsole)
    {
        IAnsiConsole console = ConsoleFrom(resolver) ?? fallbackConsole ?? AnsiConsole.Console;
        if (exception is CommandParseException parseException)
        {
            if (parseException.Pretty is { } usage)
            {
                console.Write(usage);
            }

            return ExitCodes.ConfigError;
        }

        if (exception is CommandRuntimeException usageException)
        {
            console.MarkupLine($"[red]Error:[/] {TextFormatting.EscapeLine(usageException.Message)}");
            return ExitCodes.ConfigError;
        }

        if (RuntimeFrom(resolver)?.TryRenderJsonFailure($"Unexpected internal error: {exception.Message}") == true)
        {
            return ExitCodes.InternalError;
        }

        console.MarkupLine($"[red]Unexpected internal error:[/] {TextFormatting.EscapeLine(exception.Message)}");
        if (IsVerbose(resolver))
        {
            console.WriteException(exception);
        }

        return ExitCodes.InternalError;
    }

    private static IAnsiConsole? ConsoleFrom(ITypeResolver? resolver)
    {
        return resolver?.Resolve(typeof(IAnsiConsole)) as IAnsiConsole;
    }

    private static bool IsVerbose(ITypeResolver? resolver)
    {
        return RuntimeFrom(resolver)?.IsVerbose == true;
    }

    private static ICommandRuntime? RuntimeFrom(ITypeResolver? resolver)
    {
        return resolver?.Resolve(typeof(ICommandRuntime)) as ICommandRuntime;
    }
}
