using Spectre.Console;
using Spectre.Console.Rendering;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Counts every write that reaches the console, from any thread, so that a test can tell whether anything wrote to the console
/// after a call returned.
/// </summary>
internal sealed class WriteCountingConsole(IAnsiConsole inner) : ForwardingConsole(inner)
{
    private int writes;

    /// <summary>
    /// Gets the number of writes so far.
    /// </summary>
    public int Writes => Volatile.Read(ref writes);

    /// <summary>
    /// Counts the write and forwards it to the console the test reads.
    /// </summary>
    /// <param name="renderable">The content to write.</param>
    public override void Write(IRenderable renderable)
    {
        Interlocked.Increment(ref writes);
        base.Write(renderable);
    }
}
