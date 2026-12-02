using SlnfGen.Domain.Projects;
using System.Collections.Concurrent;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Remembers the solution-relative form of each referenced project, because many projects of a run reference the same
/// project, and a reference from an imported file is the same for every project of its chain.
/// </summary>
internal sealed class RelativePathCache
{
    private readonly ConcurrentDictionary<(string From, string To), ProjectPath> paths = new();

    /// <summary>
    /// Expresses a path as relative to a folder.
    /// </summary>
    /// <param name="fromDirectory">The folder the result is relative to.</param>
    /// <param name="toPath">The path to express.</param>
    /// <returns>The relative path.</returns>
    public ProjectPath Of(ProjectPath fromDirectory, ProjectPath toPath)
    {
        if (paths.TryGetValue((fromDirectory.Value, toPath.Value), out ProjectPath known))
        {
            return known;
        }

        return paths.GetOrAdd((fromDirectory.Value, toPath.Value), ProjectPath.Relative(fromDirectory, toPath));
    }
}
