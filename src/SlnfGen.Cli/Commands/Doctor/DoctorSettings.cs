using SlnfGen.Cli.Commands.Shared;
using SlnfGen.Cli.Rendering;
using SlnfGen.Contracts.Doctor;
using Spectre.Console.Cli;
using System.ComponentModel;

namespace SlnfGen.Cli.Commands.Doctor;

/// <summary>
/// The options of the doctor command: the configuration file to check, plus the shared options.
/// </summary>
internal sealed class DoctorSettings : CommonCommandSettings
{
    /// <summary>
    /// Gets or sets the configuration file to check, or null for the default.
    /// </summary>
    [CommandArgument(0, "[config]")]
    [Description("The configuration file to check. Defaults to slnfgen.json in the current directory.")]
    public string? ConfigPath
    {
        get;
        set;
    }

    /// <summary>
    /// Builds the request that the use case receives from these options.
    /// </summary>
    /// <returns>The request.</returns>
    public DoctorRequest ToRequest()
    {
        return new DoctorRequest(ConfigPath: ConfigPath ?? DefaultNames.ConfigFileName, CollectEvidence: Format == OutputFormat.Json);
    }

}
