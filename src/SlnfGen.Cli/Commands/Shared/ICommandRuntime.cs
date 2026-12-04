using SlnfGen.Cli.Progress;
using SlnfGen.Cli.Rendering;
using SlnfGen.Domain.Results;

namespace SlnfGen.Cli.Commands.Shared;

/// <summary>
/// The run-time services that every command shares: the verbosity of the run, the progress of a use case call, and the
/// report of a failure.
/// </summary>
internal interface ICommandRuntime
{
    /// <summary>
    /// Gets a value that is true when the user passed --verbose.
    /// </summary>
    bool IsVerbose
    {
        get;
    }

    /// <summary>
    /// Records whether the run asked for verbose output, for the last-resort error handler.
    /// </summary>
    /// <param name="verbose">True when the user passed --verbose.</param>
    void RecordVerbosity(bool verbose);

    /// <summary>
    /// Records the output format of the run, for the last-resort error handler.
    /// </summary>
    /// <param name="format">The format the user asked for.</param>
    void RecordFormat(OutputFormat format);

    /// <summary>
    /// Writes an internal error as a JSON error document when the run asked for JSON output.
    /// </summary>
    /// <param name="message">The message of the error.</param>
    /// <returns>True when the error was written; false for text output, which the caller writes.</returns>
    bool TryRenderJsonFailure(string message);

    /// <summary>
    /// Runs a use case call while showing its progress.
    /// </summary>
    /// <typeparam name="TResult">The type the call returns.</typeparam>
    /// <param name="options">Decides between a live display and plain lines.</param>
    /// <param name="label">What the call is, shown until the first phase starts.</param>
    /// <param name="work">The use case call.</param>
    /// <returns>The value that the call returned.</returns>
    TResult RunWithProgress<TResult>(ProgressOptions options, string label, Func<TResult> work);

    /// <summary>
    /// Reports an error in the requested format and returns the exit code for it. A cancelled run prints nothing.
    /// </summary>
    /// <param name="error">The error that stopped the command.</param>
    /// <param name="format">The format the user asked for.</param>
    /// <param name="cancellationToken">The token of the run.</param>
    /// <returns>The exit code.</returns>
    int ReportFailure(Error error, OutputFormat format, CancellationToken cancellationToken);
}
