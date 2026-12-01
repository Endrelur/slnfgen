using System.Text.Json;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Reads the parts of the JSON that generate writes, so that the end-to-end tests state what they check.
/// </summary>
internal static class GeneratedJson
{
    /// <summary>
    /// Reads the project paths of a filter file, in the order they are written.
    /// </summary>
    /// <param name="slnfText">The text of the filter file.</param>
    /// <returns>The project paths as written in the file.</returns>
    public static string[] ProjectsOf(string slnfText)
    {
        using var document = JsonDocument.Parse(slnfText);
        return document.RootElement.GetProperty("solution").GetProperty("projects").EnumerateArray()
            .Select(project => project.GetString() ?? string.Empty)
            .ToArray();
    }

    /// <summary>
    /// Finds the one finding with an identifier in a JSON report.
    /// </summary>
    /// <param name="document">The parsed report.</param>
    /// <param name="id">The identifier to find, such as SEL003.</param>
    /// <returns>The finding as a JSON element.</returns>
    public static JsonElement FindingOf(JsonDocument document, string id)
    {
        return document.RootElement.GetProperty("findings").EnumerateArray()
            .Single(finding => string.Equals(finding.GetProperty("id").GetString(), id, StringComparison.Ordinal));
    }
}
