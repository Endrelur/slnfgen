using SlnfGen.Domain.Projects;
using System.Globalization;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Adds the references that an Include names: literal paths, unless an Exclude matches them, and the files of a wildcard that
/// are projects of the solution.
/// </summary>
internal static class ReferenceTargets
{
    private static readonly string MaxSegmentsText = GlobPattern.MaxWildcardSegments.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Adds the paths and wildcards of an expanded Include text, separated by semicolons.
    /// </summary>
    /// <param name="state">The state of the evaluation.</param>
    /// <param name="text">The expanded text.</param>
    /// <param name="excludes">The full patterns of the Exclude.</param>
    /// <param name="file">The file that holds the item.</param>
    /// <param name="line">The line of the item.</param>
    public static void AddPaths(ProjectState state, string text, List<string> excludes, SourceFile file, int line)
    {
        foreach (string part in text.Split(';'))
        {
            string trimmed = part.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            if (GlobPattern.IsWildcardSegment(trimmed))
            {
                AddWildcard(state, state.ProjectDirectory.Combine(trimmed).Value, trimmed, excludes, file, line);
                continue;
            }

            AddPath(state, state.ProjectDirectory.Combine(trimmed), excludes);
        }
    }

    /// <summary>
    /// Adds one literal path unless an Exclude matches it.
    /// </summary>
    /// <param name="state">The state of the evaluation.</param>
    /// <param name="target">The full path.</param>
    /// <param name="excludes">The full patterns of the Exclude.</param>
    public static void AddPath(ProjectState state, ProjectPath target, List<string> excludes)
    {
        foreach (string exclude in excludes)
        {
            if (GlobPattern.Matches(exclude, target.Value))
            {
                return;
            }
        }

        state.References.Add(target);
    }

    /// <summary>
    /// Expands a wildcard against the disk. A pattern that matches nothing is information; one that matches more files than
    /// the limit adds none, with a warning.
    /// </summary>
    /// <param name="state">The state of the evaluation.</param>
    /// <param name="pattern">The full pattern.</param>
    /// <param name="text">The pattern as written, for the findings.</param>
    /// <param name="excludes">The full patterns that the wildcard does not match.</param>
    /// <param name="file">The file that holds the item.</param>
    /// <param name="line">The line of the item.</param>
    public static void AddWildcard(ProjectState state, string pattern, string text, IReadOnlyList<string> excludes, SourceFile file, int line)
    {
        WildcardMatches matches = state.ExpandWildcard(pattern, excludes);
        if (matches.TooComplex)
        {
            state.Diagnostics.Note(
                UnresolvedReferenceKind.WildcardLimit,
                file.FullPath,
                line,
                "the wildcard {1} or its Exclude is too complex: it has more than {0} segments after the first wildcard, so it is not expanded",
                MaxSegmentsText,
                text);
            return;
        }

        if (matches.Capped)
        {
            string limit = WildcardExpander.DefaultMaxMatches.ToString(CultureInfo.InvariantCulture);
            state.Diagnostics.Note(
                UnresolvedReferenceKind.WildcardLimit,
                file.FullPath,
                line,
                "the wildcard {1} matches more than {0} files, so none of them is followed",
                limit,
                text);
            return;
        }

        if (matches.StopReason is not null)
        {
            state.Diagnostics.Note(
                UnresolvedReferenceKind.WildcardLimit,
                file.FullPath,
                line,
                "the wildcard {1} {0}, so none of the files it matches is followed",
                matches.StopReason,
                text);
            return;
        }

        if (matches.Files.Count == 0)
        {
            ReportNoMatch(state, text, file, line);
            return;
        }

        foreach (string path in matches.Files)
        {
            AddMatch(state, ProjectPath.From(path));
        }
    }

    private static void AddMatch(ProjectState state, ProjectPath target)
    {
        // Only a project of the solution is an edge; a matched file outside the solution is not a dependency of the solution.
        ProjectPath relative = state.Run.RelativePaths.Of(state.SolutionDirectory, target);
        if (state.SolutionProjects is null || state.SolutionProjects.Contains(relative))
        {
            state.References.Add(target);
        }
    }

    private static void ReportNoMatch(ProjectState state, string text, SourceFile file, int line)
    {
        string reason = state.IsProjectFile(file)
            ? "no file matches the wildcard"
            : $"no file matches the wildcard, in {state.Diagnostics.Display(file.FullPath)}";
        state.Diagnostics.Reference(UnresolvedReferenceKind.WildcardNoMatch, text, reason, line);
    }
}
