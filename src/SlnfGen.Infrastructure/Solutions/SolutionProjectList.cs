using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Solutions;

/// <summary>
/// Converts the entries that a solution lists into project paths relative to the solution folder, in a stable order without
/// duplicates, and sets the web site entries apart. Both solution readers end here, so an entry is normalised by one rule.
/// </summary>
internal static class SolutionProjectList
{
    /// <summary>
    /// Lists the project files of a solution as paths relative to its folder. Web site entries and solution folders are
    /// not included.
    /// </summary>
    /// <param name="entries">The entries as the solution writes them.</param>
    /// <param name="solutionDirectory">The full path of the folder that holds the solution file.</param>
    /// <returns>The project paths, sorted ignoring case and without duplicates.</returns>
    public static List<ProjectPath> From(IEnumerable<SolutionEntry> entries, string solutionDirectory)
    {
        var directory = ProjectPath.From(solutionDirectory);
        return entries
            .Where(entry => !IsWebSite(entry.Path))
            .Select(entry => ProjectPath.Relative(directory, directory.Combine(entry.Path)))
            .Distinct()
            .OrderBy(path => path.Value, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Lists the web site entries of a solution: those whose path is an address rather than a file.
    /// </summary>
    /// <param name="entries">The entries as the solution writes them.</param>
    /// <returns>The web sites in the order the solution lists them.</returns>
    public static List<SolutionWebSite> WebSitesOf(IEnumerable<SolutionEntry> entries)
    {
        return entries
            .Where(entry => IsWebSite(entry.Path))
            .Select(entry => new SolutionWebSite(Name: entry.Name, Address: entry.Path))
            .ToList();
    }

    /// <summary>
    /// Tells whether an entry is an address rather than a file: after its spaces are trimmed, it has a scheme followed by
    /// "://" (http, https, ftp, file or any other), or it starts with "http:" or "https:", in any case. The "://" separator keeps
    /// a relative path that has a colon in a folder name a project. An address that the URI parser rejects, such as one with an
    /// unescaped @ in its password, is still a site, so that it is never read as a project path and printed in full.
    /// </summary>
    /// <param name="path">The Path of the entry as the solution writes it.</param>
    /// <returns>True when the entry is an address.</returns>
    private static bool IsWebSite(string path)
    {
        string text = path.Trim();
        int separator = text.IndexOf("://", StringComparison.Ordinal);
        if (separator > 0 && IsScheme(text[..separator]))
        {
            return true;
        }

        return text.StartsWith("http:", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("https:", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsScheme(string text)
    {
        return char.IsAsciiLetter(text[0]) && text.All(character => char.IsAsciiLetterOrDigit(character) || character is '+' or '-' or '.');
    }
}
