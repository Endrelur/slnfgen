using System.Xml.Linq;

namespace SlnfGen.ArchitectureTests.Support;

/// <summary>
/// Reads the item names that MSBuild files declare, so that build rules can be checked without evaluating the build.
/// </summary>
internal static class MsBuildFiles
{
    /// <summary>
    /// Lists the Include values of the package references in an MSBuild file.
    /// </summary>
    /// <param name="document">The parsed MSBuild file.</param>
    /// <returns>The package names.</returns>
    public static IEnumerable<string> PackageReferenceNames(XDocument document)
    {
        return IncludesOf(document, "PackageReference");
    }

    /// <summary>
    /// Lists the Include values of the additional files in an MSBuild file.
    /// </summary>
    /// <param name="document">The parsed MSBuild file.</param>
    /// <returns>The paths as written in the file.</returns>
    public static IEnumerable<string> AdditionalFileIncludes(XDocument document)
    {
        return IncludesOf(document, "AdditionalFiles");
    }

    private static IEnumerable<string> IncludesOf(XDocument document, string itemName)
    {
        return document.Descendants(itemName)
            .Select(item => item.Attribute("Include")?.Value)
            .OfType<string>();
    }
}
