using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Picks the import findings out of a project's references, so that each test names the kind it checks and nothing else.
/// </summary>
internal static class ImportFindings
{
    /// <summary>
    /// Lists the references in imported files that are read but not followed, which become GEN005.
    /// </summary>
    /// <param name="references">The references of one project.</param>
    /// <returns>The unfollowed references, in the order they were found.</returns>
    public static List<UnresolvedReference> Unfollowed(ProjectReferences references)
    {
        return OfKind(references, UnresolvedReferenceKind.UnfollowedImportReference);
    }

    /// <summary>
    /// Lists the imported files that could not be read, which become GEN006.
    /// </summary>
    /// <param name="references">The references of one project.</param>
    /// <returns>The unreadable imports, in the order they were found.</returns>
    public static List<UnresolvedReference> Unreadable(ProjectReferences references)
    {
        return OfKind(references, UnresolvedReferenceKind.ImportUnreadable);
    }

    /// <summary>
    /// Lists the imports that repeat a file on their own chain, which become GEN006.
    /// </summary>
    /// <param name="references">The references of one project.</param>
    /// <returns>The cycle warnings, in the order they were found.</returns>
    public static List<UnresolvedReference> Cycles(ProjectReferences references)
    {
        return OfKind(references, UnresolvedReferenceKind.ImportCycle);
    }

    /// <summary>
    /// Lists the walks that stopped at a depth or count limit, which become GEN006.
    /// </summary>
    /// <param name="references">The references of one project.</param>
    /// <returns>The limit warnings, in the order they were found.</returns>
    public static List<UnresolvedReference> Limits(ProjectReferences references)
    {
        return OfKind(references, UnresolvedReferenceKind.ImportLimit);
    }

    private static List<UnresolvedReference> OfKind(ProjectReferences references, UnresolvedReferenceKind kind)
    {
        return references.Unresolved.Where(reference => reference.Kind == kind).ToList();
    }
}
