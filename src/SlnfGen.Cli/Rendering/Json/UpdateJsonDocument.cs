using SlnfGen.Contracts.Update;

namespace SlnfGen.Cli.Rendering.Json;

/// <summary>
/// The JSON document of an update run. The latest field holds the release the run compared with: the latest stable release,
/// or the version given with --version.
/// </summary>
/// <param name="Current">The version of the running build.</param>
/// <param name="Latest">The release version the run compared with.</param>
/// <param name="Outcome">The outcome, in lower case, such as <c>updateavailable</c>.</param>
/// <param name="Path">The executable that was replaced, or null when nothing was replaced.</param>
internal sealed record UpdateJsonDocument(string Current, string Latest, string Outcome, string? Path)
{
    /// <summary>
    /// Converts an update report to its JSON document.
    /// </summary>
    /// <param name="report">The report to convert.</param>
    /// <returns>The JSON document.</returns>
    public static UpdateJsonDocument From(UpdateReport report)
    {
        return new UpdateJsonDocument(
            Current: report.Current.ToString(),
            Latest: report.Target.ToString(),
            Outcome: EnumNames.Lower(report.Outcome),
            Path: report.ReplacedPath);
    }
}
