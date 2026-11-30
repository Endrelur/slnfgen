namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Writes small MSBuild project documents for tests, so that each test states only the elements it cares about.
/// </summary>
internal static class ProjectXml
{
    /// <summary>
    /// Wraps elements in an SDK-style project document.
    /// </summary>
    /// <param name="elements">The XML of the elements to place in the project's item group.</param>
    /// <returns>The project document text.</returns>
    public static string Document(params string[] elements)
    {
        string body = string.Join("\n", elements);
        return "<Project Sdk=\"Microsoft.NET.Sdk\">\n"
            + "  <ItemGroup>\n"
            + body + "\n"
            + "  </ItemGroup>\n"
            + "</Project>\n";
    }

    /// <summary>
    /// Writes a ProjectReference element that names a project with its Include attribute.
    /// </summary>
    /// <param name="include">The Include value exactly as it appears in the file.</param>
    /// <returns>The element text.</returns>
    public static string Reference(string include)
    {
        return $"    <ProjectReference Include=\"{include}\" />";
    }
}
