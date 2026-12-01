using BenchmarkDotNet.Attributes;
using SlnfGen.Application.Diff;
using SlnfGen.Benchmarks.Support;
using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Filters;
using System.Diagnostics.CodeAnalysis;

namespace SlnfGen.Benchmarks;

/// <summary>
/// Measures the filter file store: writing a filter whose bytes are already on disk, writing one whose bytes changed, and
/// the diff that compares a generated filter with the one on disk.
/// </summary>
[MemoryDiagnoser]
[SuppressMessage("Design", "CA1515", Justification = "BenchmarkDotNet generates a runner that refers to each benchmark class, so the class must be public.")]
public class FilterStoreBenchmarks
{
    private const string ScratchFolderName = "store";

    private SlnfFileStore store = null!;
    private FilterDiffer differ = null!;
    private FilterPair pair = null!;
    private string folder = string.Empty;
    private bool useAllButLast;

    /// <summary>
    /// Gets or sets the fixture whose projects the filter lists: sdk, roslyn or aspnetcore.
    /// </summary>
    [Params("sdk", "roslyn", "aspnetcore")]
    public string Repo { get; set; } = "sdk";

    /// <summary>
    /// Creates a scratch folder, writes the everything filter once so the file on disk matches it, and prepares a second
    /// filter that differs by one project.
    /// </summary>
    [GlobalSetup]
    public void Setup()
    {
        LoadedSolution loaded = SolutionLoader.Load(Repo);
        folder = Path.Combine(Path.GetTempPath(), "slnfgen-benchmarks", ScratchFolderName, Repo);
        pair = FilterPair.Create(loaded, folder);
        store = new SlnfFileStore();
        differ = new FilterDiffer();
        _ = store.Write(pair.FilePath, pair.Everything);
    }

    /// <summary>
    /// Removes the scratch folder that the benchmarks wrote.
    /// </summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    /// Writes a filter whose content already matches the file, which reads the file and compares bytes.
    /// </summary>
    /// <returns>Whether the write reported the file as unchanged.</returns>
    [Benchmark]
    public bool WriteUnchanged()
    {
        Result<WriteOutcome> outcome = store.Write(pair.FilePath, pair.Everything);
        return outcome.TryGetValue(out WriteOutcome value) && value == WriteOutcome.Unchanged;
    }

    /// <summary>
    /// Alternates between two filters so that every call changes the file and performs the atomic replace.
    /// </summary>
    /// <returns>Whether the write replaced the file.</returns>
    [Benchmark]
    public bool WriteChanged()
    {
        useAllButLast = !useAllButLast;
        SolutionFilter filter = useAllButLast ? pair.AllButLast : pair.Everything;
        Result<WriteOutcome> outcome = store.Write(pair.FilePath, filter);
        return outcome.TryGetValue(out WriteOutcome value) && value == WriteOutcome.Written;
    }

    /// <summary>
    /// Compares the generated filter with the filter on disk, which is what the diff and check modes do.
    /// </summary>
    /// <returns>The number of projects added and removed.</returns>
    [Benchmark]
    public int DiffAgainstExisting()
    {
        FilterDiff diff = differ.Diff(existing: pair.Everything, generated: pair.AllButLast);
        return diff.Added.Count + diff.Removed.Count;
    }
}
