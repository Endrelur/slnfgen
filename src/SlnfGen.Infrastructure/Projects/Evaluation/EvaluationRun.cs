using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using SlnfGen.Infrastructure.Files;
using System.Collections.Concurrent;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Holds what the evaluations of one run share: each imported file parsed once, and the answers about the disk. Projects read
/// in parallel share it, so each entry is created once, whichever thread asks first.
/// </summary>
internal sealed class EvaluationRun
{
    private const string ImportedFileDescription = "Imported file";

    private readonly ConcurrentDictionary<string, Lazy<Result<ProjectDocument>>> documents = new(ImportPaths.Comparer);
    private int parsedCount;

    /// <summary>
    /// Gets the answers about the disk.
    /// </summary>
    public ProbeCache Probes { get; } = new();

    private readonly ConcurrentDictionary<string, SourceFile> sources = new(ImportPaths.Comparer);

    /// <summary>
    /// Gets the source of a file, made once per run, so that the reserved properties of the file are computed once.
    /// </summary>
    /// <param name="fullPath">The full path of the file.</param>
    /// <returns>The source of the file.</returns>
    public SourceFile SourceOf(string fullPath)
    {
        return sources.GetOrAdd(fullPath, path => SourceFile.Of(ProjectPath.From(path)));
    }

    /// <summary>
    /// Gets the number of files that were parsed in this run. A file that could not be read is counted too.
    /// </summary>
    public int ParsedCount => Volatile.Read(ref parsedCount);

    /// <summary>
    /// Gets an imported file, parsing it on the first request and returning the same result afterwards.
    /// </summary>
    /// <param name="fullPath">The full path of the file.</param>
    /// <returns>The parsed file, or the failure that names the path and the reason it could not be read.</returns>
    public Result<ProjectDocument> Document(string fullPath)
    {
        Lazy<Result<ProjectDocument>> entry = documents.GetOrAdd(
            fullPath,
            path => new Lazy<Result<ProjectDocument>>(() => Parse(path), LazyThreadSafetyMode.ExecutionAndPublication));
        return entry.Value;
    }

    private Result<ProjectDocument> Parse(string fullPath)
    {
        Interlocked.Increment(ref parsedCount);
        var failure = new BoundaryFailure(ErrorCode.ProjectUnreadable, fullPath, ImportedFileDescription);
        return BoundedFileReader.Read(
            fullPath,
            FileSizeLimits.SolutionAndProjectBytes,
            failure,
            stream => DocumentParser.Read(stream, fullPath, isProject: false));
    }
}
