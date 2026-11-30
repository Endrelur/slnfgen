using SlnfGen.Contracts.Progress;

namespace SlnfGen.Cli.Progress;

/// <summary>
/// Forwards progress reports to the display that is attached, and discards them when none is attached. Reports can arrive
/// from worker threads, so the attached display is read atomically.
/// </summary>
internal sealed class SwitchableProgressReporter : ISwitchableProgressReporter
{
    private IProgressReporter? attached;

    /// <summary>
    /// Sends the reports of the use case to a display until it is detached.
    /// </summary>
    /// <param name="reporter">The display that receives the reports.</param>
    public void Attach(IProgressReporter reporter)
    {
        Volatile.Write(ref attached, reporter);
    }

    /// <summary>
    /// Stops sending reports to the attached display.
    /// </summary>
    public void Detach()
    {
        Volatile.Write(ref attached, null);
    }

    /// <summary>
    /// Forwards the start of a phase to the attached display.
    /// </summary>
    /// <param name="phase">The name of the phase.</param>
    /// <param name="total">The number of steps the phase reports.</param>
    public void Start(string phase, int total)
    {
        Volatile.Read(ref attached)?.Start(phase, total);
    }

    /// <summary>
    /// Forwards one completed step to the attached display.
    /// </summary>
    public void Advance()
    {
        Volatile.Read(ref attached)?.Advance();
    }

    /// <summary>
    /// Forwards the end of a phase to the attached display.
    /// </summary>
    public void Complete()
    {
        Volatile.Read(ref attached)?.Complete();
    }
}
