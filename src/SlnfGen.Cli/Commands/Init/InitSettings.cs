using SlnfGen.Cli.Commands.Shared;
using SlnfGen.Contracts.Init;
using Spectre.Console.Cli;
using System.ComponentModel;

namespace SlnfGen.Cli.Commands.Init;

/// <summary>
/// The options of the init command: the file name, the solution the file points at, and the folder to create it in.
/// </summary>
internal sealed class InitSettings : CommonCommandSettings
{
    /// <summary>
    /// Gets or sets the name of the configuration file to create, or null for slnfgen.json.
    /// </summary>
    [CommandArgument(0, "[name]")]
    [Description("The name of the configuration file to create. Defaults to slnfgen.json.")]
    public string? FileName
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets the solution that the configuration points at, or null to use the only solution in the folder.
    /// </summary>
    [CommandOption("-s|--solution <SOLUTION>")]
    [Description("The .sln or .slnx file that the configuration points at. Needed when the folder holds several.")]
    public string? Solution
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets the folder to create the configuration file in, or null for the working directory.
    /// </summary>
    [CommandOption("-o|--output <DIRECTORY>")]
    [Description("The folder to create the configuration file in. Defaults to the current directory.")]
    public string? OutputDirectory
    {
        get;
        set;
    }

    /// <summary>
    /// Builds the request that the use case receives from these options.
    /// </summary>
    /// <param name="workingDirectory">The folder that the configuration file and the solution search start from by default.</param>
    /// <returns>The request.</returns>
    public InitRequest ToRequest(string workingDirectory)
    {
        string directory = OutputDirectory ?? workingDirectory;
        string configPath = Path.Combine(directory, FileName ?? DefaultNames.ConfigFileName);
        return new InitRequest(ConfigPath: configPath, SolutionPath: Solution, WorkingDirectory: workingDirectory);
    }

}
