using Shouldly;
using Spectre.Console;
using Spectre.Console.Testing;
using Xunit;

namespace SlnfGen.Cli.Tests.Progress;

/// <summary>
/// Checks the assumption that parallel project reads rely on: a progress task that several worker threads increment at the
/// same time ends with the exact total, so the progress bar never under-counts a parallel run.
/// </summary>
public sealed class ProgressTaskThreadSafetyTests
{
    [Fact]
    public void IncrementFromManyThreads_EndsWithTheExactTotal()
    {
        using TestConsole console = new();
        console.Interactive();
        console.EmitAnsiSequences();

        double finalValue = console.Progress().AutoRefresh(enabled: false).Start(context =>
        {
            ProgressTask task = context.AddTask("Reading projects", autoStart: true, maxValue: 20_000);
            Parallel.For(0, 20_000, _ => task.Increment(value: 1));
            return task.Value;
        });

        finalValue.ShouldBe(20_000);
    }
}
