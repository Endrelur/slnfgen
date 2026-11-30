using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// The outcome of resolving one reference: the project it names, or the reference that was skipped with its kind and
/// reason. Exactly one of the two is set.
/// </summary>
/// <param name="Target">The referenced project relative to the solution folder, or null when the reference was skipped.</param>
/// <param name="Skipped">The skipped reference, or null when the reference names a project.</param>
internal sealed record ReferenceResolution(ProjectPath? Target, UnresolvedReference? Skipped)
{
    /// <summary>
    /// Creates the outcome of a reference that names a project.
    /// </summary>
    /// <param name="target">The referenced project, relative to the solution folder.</param>
    /// <returns>The outcome.</returns>
    public static ReferenceResolution Resolved(ProjectPath target)
    {
        return new ReferenceResolution(Target: target, Skipped: null);
    }

    /// <summary>
    /// Creates the outcome of a reference that cannot name a project.
    /// </summary>
    /// <param name="reference">The skipped reference, with its kind and reason.</param>
    /// <returns>The outcome.</returns>
    public static ReferenceResolution Skip(UnresolvedReference reference)
    {
        return new ReferenceResolution(Target: null, Skipped: reference);
    }
}
