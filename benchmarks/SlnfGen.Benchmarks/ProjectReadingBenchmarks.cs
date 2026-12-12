using BenchmarkDotNet.Attributes;
using SlnfGen.Benchmarks.Support;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Projects;
using System.Diagnostics.CodeAnalysis;

namespace SlnfGen.Benchmarks;

/// <summary>
/// Measures reading the references of every project file of a fixture solution, one file at a time, with the streaming
/// XML reader that the tool uses.
/// </summary>
[MemoryDiagnoser]
[SuppressMessage("Design", "CA1515", Justification = "BenchmarkDotNet generates a runner that refers to each benchmark class, so the class must be public.")]
public class ProjectReadingBenchmarks
{
    private IProjectReferenceReader reader = null!;
    private ProjectReadRequest[] requests = [];
    private ProjectReadRequest largestRequest = null!;

    /// <summary>
    /// Gets or sets the fixture to read: sdk, roslyn or aspnetcore.
    /// </summary>
    [Params("sdk", "roslyn", "aspnetcore")]
    public string Repo { get; set; } = "sdk";

    /// <summary>
    /// Reads the solution once and prepares one read request per project.
    /// </summary>
    [GlobalSetup]
    public void Setup()
    {
        LoadedSolution loaded = SolutionLoader.Load(Repo);
        reader = new ProjectReferenceReaderFactory().Create(followImports: false, collectEvidence: false);
        requests = loaded.RequestsForEveryProject();
        largestRequest = loaded.RequestForLargestProject();
    }

    /// <summary>
    /// Reads every project file of the solution, and returns the number of resolved references so the work is not removed.
    /// </summary>
    /// <returns>The number of resolved references over all projects.</returns>
    [Benchmark]
    public int ReadEveryProject()
    {
        int resolved = 0;
        foreach (ProjectReadRequest request in requests)
        {
            resolved += CountResolved(reader.Read(request));
        }

        return resolved;
    }

    /// <summary>
    /// Reads the largest project file of the solution, so that the cost of one file can be read apart from the count.
    /// </summary>
    /// <returns>The number of resolved references of that project.</returns>
    [Benchmark]
    public int ReadLargestProject()
    {
        return CountResolved(reader.Read(largestRequest));
    }

    private static int CountResolved(Result<ProjectReferences> read)
    {
        return read.TryGetValue(out ProjectReferences? references) ? references.Resolved.Count : 0;
    }
}
