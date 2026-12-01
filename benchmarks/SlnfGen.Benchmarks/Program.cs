using BenchmarkDotNet.Running;

namespace SlnfGen.Benchmarks;

/// <summary>
/// Starts the benchmarks, or with <c>--probe fixture</c> runs the cold phase probe once in this process.
/// </summary>
internal static class Program
{
    private const string ProbeSwitch = "--probe";
    private const string StartupSwitch = "--probe-startup";
    private const string StageSwitch = "--probe-stages";

    internal static void Main(string[] args)
    {
        if (args.Length == 2 && string.Equals(args[0], ProbeSwitch, StringComparison.Ordinal))
        {
            ColdPhaseProbe.Run(args[1]);
            return;
        }

        if (args.Length == 2 && string.Equals(args[0], StageSwitch, StringComparison.Ordinal))
        {
            PipelineStageProbe.Run(args[1]);
            return;
        }

        if (args.Length == 1 && string.Equals(args[0], StartupSwitch, StringComparison.Ordinal))
        {
            StartupProbe.Run();
            return;
        }

        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
    }
}
