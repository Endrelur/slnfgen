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
    /// Lists the web site entries of a solution: those whose path is an http or https address rather than a file.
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
    /// Tells whether an entry is an address of a web site. The scheme must be http or https and the address must have its
    /// "://" separator, so that a relative path that has a colon in a folder name is still a project.
    /// </summary>
    /// <param name="path">The Path of the entry as the solution writes it.</param>
    /// <returns>True when the entry is a web address.</returns>
    private static bool IsWebSite(string path)
    {
        if (!Uri.TryCreate(path, UriKind.Absolute, out Uri? address))
        {
            return false;
        }

        bool isWebScheme = address.Scheme is "http" or "https";
        return isWebScheme && path.StartsWith(address.Scheme + "://", StringComparison.OrdinalIgnoreCase);
    }
}
