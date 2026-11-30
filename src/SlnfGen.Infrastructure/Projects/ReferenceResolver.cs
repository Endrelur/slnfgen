using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Turns the text of one reference into a path relative to the solution folder. Text that cannot be known without
/// MSBuild evaluation, such as item transforms and wildcards, is skipped with the kind and reason the user will see.
/// </summary>
internal sealed class ReferenceResolver(
    ProjectPath projectDirectory,
    ProjectPath solutionDirectory,
    IReadOnlyDictionary<string, string> userProperties)
{
    private static readonly char[] WildcardCharacters = ['*', '?'];

    private readonly MSBuildPropertyExpander expander = new(projectDirectory, solutionDirectory, userProperties);

    /// <summary>
    /// Resolves the Include text of one reference.
    /// </summary>
    /// <param name="include">The Include value exactly as written in the project file.</param>
    /// <returns>The target relative to the solution folder, or the skipped reference with its kind and reason.</returns>
    public ReferenceResolution Resolve(string include)
    {
        if (string.IsNullOrWhiteSpace(include))
        {
            return SkipAs(include, UnresolvedReferenceKind.MissingInclude, "Include is empty");
        }

        if (include.Contains("@(", StringComparison.Ordinal))
        {
            return SkipAs(include, UnresolvedReferenceKind.ItemTransform, "item transforms are not evaluated");
        }

        if (include.IndexOfAny(WildcardCharacters) >= 0)
        {
            return SkipAs(include, UnresolvedReferenceKind.Wildcard, "wildcards are not expanded");
        }

        Result<string> expansion = expander.Expand(include);
        if (!expansion.TryGetValue(out string? expanded))
        {
            expansion.TryGetError(out Error expansionError);
            return SkipAs(include, UnresolvedReferenceKind.UndefinedProperty, expansionError.Message);
        }

        ProjectPath absoluteTarget = AbsoluteTargetOf(expanded, projectDirectory);
        return ReferenceResolution.Resolved(ProjectPath.Relative(solutionDirectory, absoluteTarget));
    }

    private static ProjectPath AbsoluteTargetOf(string expanded, ProjectPath projectDirectory)
    {
        if (RootedPath.IsRooted(expanded))
        {
            return RootedPath.Normalise(expanded);
        }

        return projectDirectory.Combine(expanded);
    }

    private static ReferenceResolution SkipAs(string include, UnresolvedReferenceKind kind, string reason)
    {
        var reference = new UnresolvedReference(Include: include, Reason: reason, Kind: kind);
        return ReferenceResolution.Skip(reference);
    }
}
