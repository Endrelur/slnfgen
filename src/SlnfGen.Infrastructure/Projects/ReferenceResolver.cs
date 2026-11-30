using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Turns the text of one reference into a path relative to the solution folder. Text that cannot be known without
/// MSBuild evaluation, such as item transforms and wildcards, is refused with the reason the user will see.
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
    /// <returns>The target relative to the solution folder, or a failure whose message is the reason it is unresolved.</returns>
    public Result<ProjectPath> Resolve(string include)
    {
        if (string.IsNullOrWhiteSpace(include))
        {
            return Unresolved("Include is empty");
        }

        if (include.Contains("@(", StringComparison.Ordinal))
        {
            return Unresolved("item transforms are not evaluated");
        }

        if (include.IndexOfAny(WildcardCharacters) >= 0)
        {
            return Unresolved("wildcards are not expanded");
        }

        return expander.Expand(include).Map(expanded =>
            ProjectPath.Relative(solutionDirectory, AbsoluteTargetOf(expanded, projectDirectory)));
    }

    private static ProjectPath AbsoluteTargetOf(string expanded, ProjectPath projectDirectory)
    {
        if (RootedPath.IsRooted(expanded))
        {
            return RootedPath.Normalise(expanded);
        }

        return projectDirectory.Combine(expanded);
    }

    private static Result<ProjectPath> Unresolved(string reason)
    {
        return Result.Failure<ProjectPath>(new Error(ErrorCode.ProjectUnreadable, reason));
    }
}
