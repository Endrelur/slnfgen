using SlnfGen.Domain.Projects;

namespace SlnfGen.Domain.Filters;

/// <summary>
/// Where a filter file is written. Missing parts fall back to defaults chosen by the configuration loader.
/// </summary>
/// <param name="Directory">The folder for the filter file, or null for the default folder.</param>
/// <param name="FileName">The file name, or null to derive it from the filter name.</param>
public sealed record OutputSpec(string? Directory, string? FileName)
{
    /// <summary>
    /// The extension of every filter file.
    /// </summary>
    public const string Extension = ".slnf";

    /// <summary>
    /// Gets the file name of the filter file: the configured one, or the default that follows the filter name.
    /// </summary>
    /// <param name="filterName">The name of the filter.</param>
    /// <returns>The file name, with its extension.</returns>
    public string FileNameFor(string filterName)
    {
        return FileName ?? (filterName + Extension);
    }

    /// <summary>
    /// Resolves the full path of the filter file. This is the only place that builds it, so the collision check and the
    /// write name the same file.
    /// </summary>
    /// <param name="configDirectory">The folder of the configuration file, which a relative folder resolves against.</param>
    /// <param name="filterName">The name of the filter.</param>
    /// <returns>The path of the filter file.</returns>
    public ProjectPath PathIn(ProjectPath configDirectory, string filterName)
    {
        ProjectPath directory = Directory is null ? configDirectory : configDirectory.Combine(Directory);
        return directory.Combine(FileNameFor(filterName));
    }
}
