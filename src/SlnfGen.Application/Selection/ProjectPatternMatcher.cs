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
