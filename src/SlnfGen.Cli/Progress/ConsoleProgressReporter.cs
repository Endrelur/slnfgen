using SlnfGen.Contracts.Progress;
using Spectre.Console;

namespace SlnfGen.Cli.Progress;

/// <summary>
/// Shows each phase of a use case as one task on a live progress display. The task for the wait before the first phase
/// is a spinner, and each phase after it is a progress bar.
/// </summary>
internal sealed class ConsoleProgressReporter(ProgressContext context, ProgressTask waitingTask) : IProgressReporter
{
    private ProgressTask? currentTask = waitingTask;

    /// <summary>
    /// Replaces the waiting task with a task that tracks the new phase.
    /// </summary>
    /// <param name="phase">The name of the phase.</param>
    /// <param name="total">The number of steps the phase reports.</param>
    public void Start(string phase, int total)
    {
        StopCurrentTask();
        currentTask = context.AddTask(phase, autoStart: true, maxValue: total);
    }

    /// <summary>
    /// Moves the current task forward by one step. Worker threads may call this at the same time.
    /// </summary>
    public void Advance()
    {
        Volatile.Read(ref currentTask)?.Increment(value: 1);
    }

    /// <summary>
    /// Marks the current phase as finished.
    /// </summary>
    public void Complete()
    {
        StopCurrentTask();
    }

    /// <summary>
    /// Stops the task that is still running, so that the display shows nothing as still in progress when the run ends.
    /// </summary>
    public void Finish()
    {
        StopCurrentTask();
    }

    private void StopCurrentTask()
    {
        currentTask?.StopTask();
        currentTask = null;
    }
}
