using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The ProjectReference items of one project in the order they were added, with Remove applied. A reference is identified by
/// its full path, compared the way the platform compares paths.
/// </summary>
internal sealed class ReferenceList
{
    private readonly List<ReferenceEntry> entries = [];

    /// <summary>
    /// Gets the targets of the references that remain, in the order they were added.
    /// </summary>
    public IEnumerable<ProjectPath> Targets => entries.Select(entry => entry.Target);

    /// <summary>
    /// Adds a reference.
    /// </summary>
    /// <param name="target">The full path of the referenced project.</param>
    public void Add(ProjectPath target)
    {
        entries.Add(new ReferenceEntry(target.Value, target));
    }

    /// <summary>
    /// Removes every earlier reference to a project. A Remove that comes before an Include leaves that Include alone.
    /// </summary>
    /// <param name="target">The full path of the project to remove.</param>
    public void Remove(ProjectPath target)
    {
        entries.RemoveAll(entry => ImportPaths.Comparer.Equals(entry.Key, target.Value));
    }

    /// <summary>
    /// One reference: the key that Remove compares, and the path.
    /// </summary>
    /// <param name="Key">The full path text of the target.</param>
    /// <param name="Target">The target.</param>
    private readonly record struct ReferenceEntry(string Key, ProjectPath Target);
}
