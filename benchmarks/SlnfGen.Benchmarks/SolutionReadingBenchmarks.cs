using BenchmarkDotNet.Attributes;
using SlnfGen.Benchmarks.Support;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Solutions;
using System.Diagnostics.CodeAnalysis;

namespace SlnfGen.Benchmarks;

/// <summary>
/// Measures reading the root solution file of a fixture, which every run does once per distinct solution: the parse of the
/// solution library and the conversion of its project list into project paths.
/// </summary>
[MemoryDiagnoser]
[SuppressMessage("Design", "CA1515", Justification = "BenchmarkDotNet generates a runner that refers to each benchmark class, so the class must be public.")]
public class SolutionReadingBenchmarks
{
    private SolutionReader reader = null!;
    private string solutionPath = string.Empty;

    /// <summary>
    /// Gets or sets the fixture whose solution is read: sdk, roslyn or aspnetcore.
    /// </summary>
    [Params("sdk", "roslyn", "aspnetcore")]
    public string Repo { get; set; } = "sdk";

    /// <summary>
    /// Creates the reader and finds the solution path of the fixture.
    /// </summary>
    [GlobalSetup]
    public void Setup()
    {
        reader = new SolutionReader();
        solutionPath = FixtureFiles.Get(Repo).SolutionPath;
    }

    /// <summary>
    /// Reads the solution and returns the number of projects it lists.
    /// </summary>
    /// <returns>The number of projects, or -1 when the read fails.</returns>
    [Benchmark]
    public int ReadSolution()
    {
        Result<SolutionModel> read = reader.Read(solutionPath);
        return read.TryGetValue(out SolutionModel? model) ? model.Projects.Count : -1;
    }
}
