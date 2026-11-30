namespace SlnfGen.Cli.Progress;

/// <summary>
/// Runs one use case call while showing its progress, either as a live display or as plain lines.
/// </summary>
internal interface IProgressSession
{
    /// <summary>
    /// Runs the work and shows its progress for the duration of the call.
    /// </summary>
    /// <typeparam name="TResult">The type the work returns.</typeparam>
    /// <param name="options">Decides between a live display and plain lines.</param>
    /// <param name="label">What the work is, shown while it has not yet reported a phase.</param>
    /// <param name="work">The use case call.</param>
    /// <returns>The value that the work returned.</returns>
    TResult Run<TResult>(ProgressOptions options, string label, Func<TResult> work);
}
