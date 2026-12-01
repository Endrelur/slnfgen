using System.Collections.Concurrent;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Finds the nearest file of one Directory.Build name at or above a folder, as MSBuild does. Each folder's answer is kept for
/// the run, so that the folders above many projects are probed once.
/// </summary>
internal sealed class DirectoryBuildFinder(string fileName)
{
    private readonly ConcurrentDictionary<string, string?> nearestByFolder = new(ImportPaths.Comparer);

    /// <summary>
    /// Gets the nearest file of this name in the folder or in a folder above it.
    /// </summary>
    /// <param name="folder">The full path of the folder where the search starts.</param>
    /// <returns>The full path of the file, or null when no folder at or above the start has one.</returns>
    public string? NearestFrom(string folder)
    {
        if (nearestByFolder.TryGetValue(folder, out string? known))
        {
            return known;
        }

        string candidate = Path.Combine(folder, fileName);
        string? found = null;
        if (File.Exists(candidate))
        {
            found = candidate;
        }
        else
        {
            string? parent = Path.GetDirectoryName(folder);
            if (parent is not null)
            {
                found = NearestFrom(parent);
            }
        }

        nearestByFolder[folder] = found;
        return found;
    }
}
