using System.Xml.Linq;

namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// The project paths that a .slnx lists, read with LINQ to XML so that the check does not depend on the tool's own reader.
/// Folders and files of the solution are not projects and are not read.
/// </summary>
internal sealed class SolutionProjects(IReadOnlyList<string> listedPaths)
{
    private readonly HashSet<string> paths = new(
        listedPaths.Select(path => path.Replace('\\', '/')),
        StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the number of Project elements in the solution, including any that name the same path twice.
    /// </summary>
    public int ListedCount => listedPaths.Count;

    /// <summary>
    /// Reads the Project elements of a .slnx file.
    /// </summary>
    /// <param name="solutionPath">The full path of the .slnx file.</param>
    /// <returns>The projects that the solution lists.</returns>
    public static SolutionProjects Read(string solutionPath)
    {
        var document = XDocument.Load(solutionPath);
        var listed = document.Descendants("Project")
            .Select(element => (string?)element.Attribute("Path") ?? string.Empty)
            .ToList();
        return new SolutionProjects(listed);
    }

    /// <summary>
    /// Checks whether the solution lists a project, comparing paths without regard to separator or letter case.
    /// </summary>
    /// <param name="relativePath">The project path, relative to the solution folder.</param>
    /// <returns>True when the solution lists the project.</returns>
    public bool Contains(string relativePath)
    {
        return paths.Contains(relativePath.Replace('\\', '/'));
    }
}
