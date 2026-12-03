using SlnfGen.Domain.Projects;
using System.Globalization;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Expands an import path that has wildcards (accuracy-gaps T6, G6): the files that the pattern matches on disk, in the order that
/// MSBuild imports them, without the importing file and the files on its chain (those are skipped, not reported as a cycle). A
/// limit that stops the expansion adds no file and says so in a finding. Each match is then read like a literal import, with its
/// size limit, its depth, its count of imports and its failure description, so a wildcard cannot read more than a literal can.
/// </summary>
internal static class WildcardImport
{
    private static readonly string MaxSegmentsText = GlobPattern.MaxWildcardSegments.ToString(CultureInfo.InvariantCulture);
    private static readonly string MaxMatchesText = WildcardExpander.DefaultMaxMatches.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Gets the files that an import with a wildcard imports, in import order.
    /// </summary>
    /// <param name="state">The state of the evaluation, which holds the run's wildcard cache, the import chain and the findings.</param>
    /// <param name="file">The file that holds the import.</param>
    /// <param name="pattern">The import path as the file writes it after its properties are expanded, with * or ?.</param>
    /// <param name="line">The line of the import.</param>
    /// <returns>The files to read, in order; empty when the pattern matches nothing or a limit stops it.</returns>
    public static IReadOnlyList<string> FilesOf(ProjectState state, SourceFile file, string pattern, int line)
    {
        string full = ProjectPath.From(file.Directory).Combine(pattern).Value;
        WildcardMatches matches = state.Run.Wildcards.Get(full, []);
        if (matches.TooComplex)
        {
            state.Diagnostics.Note(
                UnresolvedReferenceKind.WildcardLimit,
                file.FullPath,
                line,
                "the import {1} has more than {0} segments after its first wildcard, so it is not expanded and the files it names are not read",
                MaxSegmentsText,
                pattern);
            return [];
        }

        if (matches.Capped)
        {
            state.Diagnostics.Note(
                UnresolvedReferenceKind.WildcardLimit,
                file.FullPath,
                line,
                "the import {1} matches more than {0} files, so none of them is read",
                MaxMatchesText,
                pattern);
            return [];
        }

        if (matches.StopReason is not null)
        {
            state.Diagnostics.Note(
                UnresolvedReferenceKind.WildcardLimit,
                file.FullPath,
                line,
                "the import {1} {0}, so none of the files it matches is read",
                matches.StopReason,
                pattern);
            return [];
        }

        if (matches.Links > 0)
        {
            state.Diagnostics.Note(
                UnresolvedReferenceKind.ImportUndecided,
                file.FullPath,
                line,
                "{0} of the files that the import {1} matches are symbolic links, and were not read",
                matches.Links.ToString(CultureInfo.InvariantCulture),
                pattern);
        }

        List<string> files = [.. matches.ImportOrder.Where(path => !IsSelfOrChain(state, file, path))];
        List<string> outside = [.. files.Where(path => !ImportPaths.IsInsideSolution(path, state.SolutionDirectory.Value))];
        if (outside.Count > 0)
        {
            state.Diagnostics.HideNames(new OutsideWildcardImport(file.FullPath, line, pattern, outside.Count), outside);
        }

        return files;
    }

    private static bool IsSelfOrChain(ProjectState state, SourceFile file, string path)
    {
        return string.Equals(path, file.FullPath, StringComparison.Ordinal) || state.ImportChain.Contains(path);
    }
}
