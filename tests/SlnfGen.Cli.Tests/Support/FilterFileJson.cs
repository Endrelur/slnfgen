using System.Text.Json;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Reads the parts of the JSON documents that the commands write, so that end-to-end tests assert on the values a user
/// sees rather than on the layout of the text.
/// </summary>
internal static class FilterFileJson
{
    /// <summary>
    /// Lists the project paths that a filter file names, in the order the file lists them.
    /// </summary>
    /// <param name="filterText">The text of the filter file.</param>
    /// <returns>The project paths.</returns>
    public static string[] ProjectsOf(string filterText)
    {
        using var document = JsonDocument.Parse(filterText);
        return StringsOf(document.RootElement.GetProperty("solution"), "projects");
    }

    /// <summary>
    /// Reads an array of strings from an object.
    /// </summary>
    /// <param name="element">The object that holds the array.</param>
    /// <param name="propertyName">The name of the array property.</param>
    /// <returns>The strings, in order.</returns>
    public static string[] StringsOf(JsonElement element, string propertyName)
    {
        return element.GetProperty(propertyName).EnumerateArray()
            .Select(item => item.GetString() ?? string.Empty)
            .ToArray();
    }
}
