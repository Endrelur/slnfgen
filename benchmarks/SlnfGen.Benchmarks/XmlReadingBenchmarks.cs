using BenchmarkDotNet.Attributes;
using SlnfGen.Benchmarks.Support;
using System.Diagnostics.CodeAnalysis;

namespace SlnfGen.Benchmarks;

/// <summary>
/// Separates the cost of the XML stream itself from the cost of the reference scanner, by reading every project file with a
/// bare forward-only reader that touches no element. The reader benchmark minus this one is what the scanner adds.
/// </summary>
[MemoryDiagnoser]
[SuppressMessage("Design", "CA1515", Justification = "BenchmarkDotNet generates a runner that refers to each benchmark class, so the class must be public.")]
public class XmlReadingBenchmarks
{
    private string[] projectFiles = [];

    /// <summary>
    /// Gets or sets the fixture whose project files are read: sdk, roslyn or aspnetcore.
    /// </summary>
    [Params("sdk", "roslyn", "aspnetcore")]
    public string Repo { get; set; } = "sdk";

    /// <summary>
    /// Lists the full path of every project file of the solution.
    /// </summary>
    [GlobalSetup]
    public void Setup()
    {
        projectFiles = ProjectFiles.Of(Repo);
    }

    /// <summary>
    /// Opens every project file with the production stream settings and the production reader settings, and reads every node.
    /// </summary>
    /// <returns>The number of element nodes read.</returns>
    [Benchmark(Baseline = true)]
    public int ReadNodesWithProductionSettings()
    {
        return RawXmlReads.WithProductionSettings(projectFiles);
    }

    /// <summary>
    /// Reads the same files with a reader that opens the path itself, which lets the runtime choose the stream.
    /// </summary>
    /// <returns>The number of element nodes read.</returns>
    [Benchmark]
    public int ReadNodesFromPath()
    {
        return RawXmlReads.FromPath(projectFiles);
    }
}
