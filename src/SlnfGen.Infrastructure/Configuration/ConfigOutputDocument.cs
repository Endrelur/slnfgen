using System.ComponentModel;

namespace SlnfGen.Infrastructure.Configuration;

/// <summary>
/// Describes where a filter file is written, with both parts optional.
/// </summary>
[Description("Where the generated .slnf file is written.")]
internal sealed class ConfigOutputDocument
{
    /// <summary>
    /// Gets the folder of the filter file. Relative to the folder of the configuration file.
    /// </summary>
    [Description("Folder of the .slnf file, relative to the configuration file. Created when missing.")]
    public string? Directory
    {
        get; init;
    }

    /// <summary>
    /// Gets the file name of the filter. It must end in .slnf and must not contain a path separator.
    /// </summary>
    [Description("File name of the .slnf file. Must end in .slnf and must not contain a path separator.")]
    public string? FileName
    {
        get; init;
    }
}
