using SlnfGen.Domain.Projects;
using System.Collections.Concurrent;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Answers the questions about the disk that the evaluator asks: whether a file exists, and the nearest file of a name above a
/// folder. Each answer is kept for the run, so a folder that many projects share is probed once. Safe to share between threads.
/// </summary>
internal sealed class ProbeCache
{
    private readonly ConcurrentDictionary<string, bool> files = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, bool> entries = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<(string FileName, string Folder), string?> nearest = new();

    /// <summary>
    /// Tells whether a regular file exists at a full path.
    /// </summary>
    /// <param name="fullPath">The full path.</param>
    /// <returns>True when the file exists.</returns>
    public bool FileExists(string fullPath)
    {
        return files.GetOrAdd(fullPath, File.Exists);
    }

    /// <summary>
    /// Tells whether a file or a folder exists at a full path, as the Exists condition does.
    /// </summary>
    /// <param name="fullPath">The full path.</param>
    /// <returns>True when the path exists.</returns>
    public bool Exists(string fullPath)
    {
        return entries.GetOrAdd(fullPath, path => File.Exists(path) || Directory.Exists(path));
    }

    /// <summary>
    /// Finds the nearest file of a name in a folder or in one of the folders above it, as GetPathOfFileAbove does.
    /// </summary>
    /// <param name="fileName">The file name to look for.</param>
    /// <param name="folder">The full path of the folder where the search starts.</param>
    /// <returns>The full path of the file, or null when no folder at or above the start has one.</returns>
    public string? FileAbove(string fileName, string folder)
    {
        return nearest.GetOrAdd((fileName, folder), key => SearchUpwards(key.FileName, key.Folder));
    }

    private string? SearchUpwards(string fileName, string folder)
    {
        var current = ProjectPath.From(folder);
        while (true)
        {
            string candidate = current.Combine(fileName).Value;
            if (FileExists(candidate))
            {
                return candidate;
            }

            ProjectPath parent = current.Directory;
            if (parent.Value.Length == 0 || string.Equals(parent.Value, current.Value, StringComparison.Ordinal))
            {
                return null;
            }

            current = parent;
        }
    }
}
