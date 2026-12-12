using SlnfGen.Cli.Composition;
using SlnfGen.Cli.Progress;
using SlnfGen.Cli.Rendering;
using SlnfGen.Cli.Rendering.Failure;
using SlnfGen.Domain.Results;

namespace SlnfGen.Cli.Commands.Shared;

/// <summary>
/// Gives every command the same run-time behaviour, and keeps the verbosity of the current run for the last-resort error
/// handler.
/// </summary>
internal sealed class CommandRuntime(
    IProgressSession progressSession,
    IEnumerable<IFailureRenderer> failureRenderers) : ICommandRuntime
{
    private OutputFormat recordedFormat = OutputFormat.Text;

    /// <summary>
    /// Gets a value that is true when the user passed --verbose.
    /// </summary>
    public bool IsVerbose
    {
        get;
        private set;
    }

    /// <summary>
    /// Records whether the run asked for verbose output, for the last-resort error handler.
    /// </summary>
    /// <param name="verbose">True when the user passed --verbose.</param>
    public void RecordVerbosity(bool verbose)
    {
        IsVerbose = verbose;
    }

    /// <summary>
    /// Records the output format of the run, for the last-resort error handler.
    /// </summary>
    /// <param name="format">The format the user asked for.</param>
    public void RecordFormat(OutputFormat format)
    {
        recordedFormat = format;
    }

    /// <summary>
    /// Writes an internal error as a JSON error document when the run asked for JSON output.
    /// </summary>
    /// <param name="message">The message of the error.</param>
    /// <returns>True when the error was written; false for text output, which the caller writes.</returns>
    public bool TryRenderJsonFailure(string message)
    {
        IFailureRenderer? renderer = failureRenderers.FirstOrDefault(candidate => candidate.Format == OutputFormat.Json);
        if (recordedFormat != OutputFormat.Json || renderer is null)
        {
            return false;
        }

        renderer.Render(new Error(ErrorCode.Unexpected, message));
        return true;
    }

    /// <summary>
    /// Runs a use case call while showing its progress.
    /// </summary>
    /// <typeparam name="TResult">The type the call returns.</typeparam>
    /// <param name="options">Decides between a live display and plain lines.</param>
    /// <param name="label">What the call is, shown until the first phase starts.</param>
    /// <param name="work">The use case call.</param>
    /// <returns>The value that the call returned.</returns>
    public TResult RunWithProgress<TResult>(ProgressOptions options, string label, Func<TResult> work)
    {
        return progressSession.Run(options, label, work);
    }

    /// <summary>
    /// Reports an error in the requested format and returns the exit code for it. A cancelled run prints nothing.
    /// </summary>
    /// <param name="error">The error that stopped the command.</param>
    /// <param name="format">The format the user asked for.</param>
    /// <param name="cancellationToken">The token of the run.</param>
    /// <returns>The exit code.</returns>
    public int ReportFailure(Error error, OutputFormat format, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return ExitCodes.Cancelled;
        }

        IFailureRenderer renderer = FormatSelection.Pick(failureRenderers, format);
        renderer.Render(error);
        return ExitCodes.ForError(error.Code);
    }
}
