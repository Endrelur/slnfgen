using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using SlnfGen.Infrastructure.Files;
using System.Collections.Concurrent;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Reads each imported file once per run and keeps the result, so that a file which many projects import is parsed once,
/// whatever the number of projects and whether or not they are read in parallel.
/// </summary>
internal sealed class ImportedFileCache
{
    private readonly ConcurrentDictionary<string, Lazy<Result<ImportedFile>>> files = new(ImportPaths.Comparer);
    private int parsedCount;

    /// <summary>
    /// Gets the number of files that were parsed in this run. A file that could not be read is counted too.
    /// </summary>
    public int ParsedCount => Volatile.Read(ref parsedCount);

    /// <summary>
    /// Gets an imported file, reading it on the first request and returning the same result afterwards.
    /// </summary>
    /// <param name="fullPath">The full path of the imported file.</param>
    /// <returns>What the file holds, or the failure that names the path and the reason it could not be read.</returns>
    public Result<ImportedFile> Get(string fullPath)
    {
        Lazy<Result<ImportedFile>> entry = files.GetOrAdd(
            fullPath,
            path => new Lazy<Result<ImportedFile>>(() => Parse(path), LazyThreadSafetyMode.ExecutionAndPublication));
        return entry.Value;
    }

    private Result<ImportedFile> Parse(string fullPath)
    {
        Interlocked.Increment(ref parsedCount);
        var failure = new BoundaryFailure(ErrorCode.ProjectUnreadable, fullPath, "Imported file");
        return BoundedFileReader.Read(fullPath, FileSizeLimits.SolutionAndProjectBytes, failure, ImportFileScanner.Read)
            .Map(file => file with
            {
                Targets = TargetsOf(fullPath, file.Imports),
            });
    }

    private static List<string> TargetsOf(string fullPath, IReadOnlyList<string> imports)
    {
        List<string> targets = [];
        foreach (string import in imports)
        {
            string? target = ImportPaths.ImportedPath(fullPath, import);
            if (target is not null)
            {
                targets.Add(target);
            }
        }

        return targets;
    }
}
