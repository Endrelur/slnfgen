using BenchmarkDotNet.Running;

namespace SlnfGen.Benchmarks;

/// <summary>
/// Starts the BenchmarkDotNet runner for the benchmarks in this assembly.
/// </summary>
internal static class Program
{
    internal static void Main(string[] args)
    {
        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
    }
}
