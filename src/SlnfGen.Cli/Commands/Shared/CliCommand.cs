using SlnfGen.Cli.Progress;
using SlnfGen.Cli.Rendering;
using SlnfGen.Domain.Results;
using Spectre.Console.Cli;

namespace SlnfGen.Cli.Commands.Shared;

/// <summary>
/// The part of a command that every command with the shared options shares: it records the verbosity of the run before
/// the command performs its work.
/// </summary>
/// <typeparam name="TSettings">The settings of the command.</typeparam>
internal abstract class CliCommand<TSettings>(ICommandRuntime runtime) : Command<TSettings>
    where TSettings : CommonCommandSettings
{
    /// <summary>
    /// Gets the services that every command uses at run time.
    /// </summary>
    protected ICommandRuntime Runtime => runtime;

    /// <summary>
    /// Records the verbosity of the run, then performs the command.
    /// </summary>
    /// <param name="context">The command context from the framework.</param>
    /// <param name="settings">The parsed settings.</param>
    /// <param name="cancellationToken">Stops the command when the user cancels the run.</param>
    /// <returns>The exit code.</returns>
    public sealed override int Execute(CommandContext context, TSettings settings, CancellationToken cancellationToken)
    {
        runtime.RecordVerbosity(settings.Verbose);
        return Perform(settings, cancellationToken);
    }

    /// <summary>
    /// Performs the command after the verbosity has been recorded.
    /// </summary>
    /// <param name="settings">The parsed settings.</param>
    /// <param name="cancellationToken">Stops the command when the user cancels the run.</param>
    /// <returns>The exit code.</returns>
    protected abstract int Perform(TSettings settings, CancellationToken cancellationToken);

    /// <summary>
    /// Runs a use call while showing its progress, then renders its value or reports its failure.
    /// </summary>
    /// <typeparam name="TValue">The value that a successful call returns.</typeparam>
    /// <param name="options">Decides between a live display and plain lines.</param>
    /// <param name="label">What the call is, shown until the first phase starts.</param>
    /// <param name="work">The use case call.</param>
    /// <param name="format">The format the user asked for, used when the call fails.</param>
    /// <param name="onSuccess">Renders the value and returns the exit code.</param>
    /// <param name="cancellationToken">The token of the run.</param>
    /// <returns>The exit code.</returns>
    protected int RunWithReport<TValue>(
        ProgressOptions options,
        string label,
        Func<Result<TValue>> work,
        OutputFormat format,
        Func<TValue, int> onSuccess,
        CancellationToken cancellationToken)
    {
        Result<TValue> result = runtime.RunWithProgress(options, label, work);
        return Finish(result, format, onSuccess, cancellationToken);
    }

    /// <summary>
    /// Renders the value of a call that succeeded, or reports the failure in the requested format.
    /// </summary>
    /// <typeparam name="TValue">The value that a successful call returns.</typeparam>
    /// <param name="result">The outcome of the call.</param>
    /// <param name="format">The format the user asked for, used when the call fails.</param>
    /// <param name="onSuccess">Renders the value and returns the exit code.</param>
    /// <param name="cancellationToken">The token of the run.</param>
    /// <returns>The exit code.</returns>
    protected int Finish<TValue>(
        Result<TValue> result,
        OutputFormat format,
        Func<TValue, int> onSuccess,
        CancellationToken cancellationToken)
    {
        return result.Match(
            onSuccess: onSuccess,
            onFailure: error => ReportFailure(error, format, cancellationToken));
    }

    /// <summary>
    /// Reports an error in the format the user asked for.
    /// </summary>
    /// <param name="error">The error that stopped the command.</param>
    /// <param name="format">The format the user asked for.</param>
    /// <param name="cancellationToken">The token of the run.</param>
    /// <returns>The exit code for the error.</returns>
    protected int ReportFailure(Error error, OutputFormat format, CancellationToken cancellationToken)
    {
        return runtime.ReportFailure(error, format, cancellationToken);
    }
}
