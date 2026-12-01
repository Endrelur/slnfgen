using Microsoft.Extensions.FileSystemGlobbing;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Application.Selection;

/// <summary>
/// Decides whether one project matches a selection pattern. A pattern without a folder separator or wildcard names
/// a project; any other pattern is a glob over the project path.
/// </summary>
internal sealed class ProjectPatternMatcher(string pattern)
{
    private const char Separator = '/';
    private const char WindowsSeparator = '\\';
    private const char Wildcard = '*';

    private static readonly char[] GlobCharacters = [Separator, WindowsSeparator, Wildcard];

    private readonly string normalizedPattern = NormalizeSeparators(pattern);
    private readonly bool matchesByName = pattern.IndexOfAny(GlobCharacters) < 0;
    private readonly Matcher pathMatcher = CreatePathMatcher(pattern);

    /// <summary>
    /// Checks whether a project matches the pattern.
    /// </summary>
    /// <param name="path">The project path, relative to the solution directory.</param>
    /// <returns>True when the project name or path matches the pattern.</returns>
    public bool Matches(ProjectPath path)
    {
        if (matchesByName)
        {
            return string.Equals(path.NameWithoutExtension, normalizedPattern, StringComparison.OrdinalIgnoreCase);
        }

        return pathMatcher.Match(CandidatePaths(path)).HasMatches;
    }

    /// <summary>
    /// Finds every project of a graph that matches the pattern. A glob is matched in one call over all candidate paths,
    /// because a call per project spends most of its time setting up the matcher (measured in docs/performance.md).
    /// </summary>
    /// <param name="graph">The graph whose projects are matched.</param>
    /// <returns>The ids of the projects that match, the same ones that <see cref="Matches"/> would select one by one.</returns>
    public ProjectSet MatchAll(ProjectGraph graph)
    {
        if (matchesByName)
        {
            return MatchByName(graph);
        }

        return MatchByGlob(graph);
    }

    private ProjectSet MatchByName(ProjectGraph graph)
    {
        ProjectSet matched = new(graph.Count);
        for (int projectId = 0; projectId < graph.Count; projectId++)
        {
            if (Matches(graph.PathOf(projectId)))
            {
                matched.Add(projectId);
            }
        }

        return matched;
    }

    private ProjectSet MatchByGlob(ProjectGraph graph)
    {
        string[] fullPaths = new string[graph.Count];
        string[] pathsWithoutExtension = new string[graph.Count];
        for (int projectId = 0; projectId < graph.Count; projectId++)
        {
            ProjectPath path = graph.PathOf(projectId);
            fullPaths[projectId] = path.Value;
            pathsWithoutExtension[projectId] = path.Directory.Combine(path.NameWithoutExtension).Value;
        }

        string[] candidates = [.. fullPaths, .. pathsWithoutExtension];
        HashSet<string> matchingCandidates = [.. pathMatcher.Match(candidates).Files.Select(match => match.Path)];
        ProjectSet matched = new(graph.Count);
        for (int projectId = 0; projectId < graph.Count; projectId++)
        {
            bool matchesFullPath = matchingCandidates.Contains(fullPaths[projectId]);
            bool matchesWithoutExtension = matchingCandidates.Contains(pathsWithoutExtension[projectId]);
            if (matchesFullPath || matchesWithoutExtension)
            {
                matched.Add(projectId);
            }
        }

        return matched;
    }

    private static string NormalizeSeparators(string rawPattern)
    {
        return rawPattern.Replace(WindowsSeparator, Separator);
    }

    private static Matcher CreatePathMatcher(string rawPattern)
    {
        Matcher matcher = new(StringComparison.OrdinalIgnoreCase);
        matcher.AddInclude(NormalizeSeparators(rawPattern));
        return matcher;
    }

    private static string[] CandidatePaths(ProjectPath path)
    {
        string pathWithoutExtension = path.Directory.Combine(path.NameWithoutExtension).Value;
        return [path.Value, pathWithoutExtension];
    }
}
