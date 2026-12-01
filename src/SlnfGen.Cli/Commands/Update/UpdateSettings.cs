using SlnfGen.Cli.Commands.Shared;
using SlnfGen.Contracts.Update;
using SlnfGen.Domain.Results;
using SlnfGen.Domain.Versions;
using Spectre.Console.Cli;
using System.ComponentModel;

namespace SlnfGen.Cli.Commands.Update;

/// <summary>
/// The options of the update command: whether to only check, which version to install, plus the shared options.
/// </summary>
internal sealed class UpdateSettings : CommonCommandSettings
{
    /// <summary>
    /// Gets or sets a value that is true when the user asked only for a report, with no change to the installed file.
    /// </summary>
    [CommandOption("--check")]
    [Description("Only report whether a different release exists. Exits with 1 when one does. Changes nothing.")]
    public bool Check
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets the version the user asked for, as text, or null for the latest stable release.
    /// </summary>
    [CommandOption("--version <VERSION>")]
    [Description("Install this version, such as 0.2.0 or 0.3.0-rc.1. An older version is installed only when asked for this way.")]
    public string? Version
    {
        get;
        set;
    }

    /// <summary>
    /// Builds the request for the use case. A version that is not valid is a usage error.
    /// </summary>
    /// <param name="currentVersion">The version of the running build.</param>
    /// <returns>The request, or an <see cref="ErrorCode.InvalidArgument"/> failure for a bad <c>--version</c>.</returns>
    public Result<UpdateRequest> ToRequest(SemanticVersion currentVersion)
    {
        if (Version is null)
        {
            return Result.Success(new UpdateRequest(currentVersion, TargetVersion: null, CheckOnly: Check));
        }

        return SemanticVersion.Parse(Version).Map(target => new UpdateRequest(currentVersion, target, Check));
    }
}
