using Spectre.Console;
using Spectre.Console.Rendering;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Forwards every call to the console it wraps, without owning it, so that the framework can hold it for a run without
/// disposing the console the test reads.
/// </summary>
internal class ForwardingConsole(IAnsiConsole inner) : IAnsiConsole
{
    public Profile Profile => inner.Profile;

    public IAnsiConsoleCursor Cursor => inner.Cursor;

    public IAnsiConsoleInput Input => inner.Input;

    public IExclusivityMode ExclusivityMode => inner.ExclusivityMode;

    public RenderPipeline Pipeline => inner.Pipeline;

    public void Clear(bool home)
    {
        inner.Clear(home);
    }

    public virtual void Write(IRenderable renderable)
    {
        inner.Write(renderable);
    }

    public void WriteAnsi(Action<AnsiWriter> action)
    {
        inner.WriteAnsi(action);
    }
}
