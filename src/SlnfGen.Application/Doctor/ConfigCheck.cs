using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Doctor;

/// <summary>
/// Reports whether the configuration file was found, parsed and validated, and what to do when it was not.
/// </summary>
internal sealed class ConfigCheck : IDoctorCheck
{
    private const string FindingId = "DOC010";

    /// <summary>
    /// Reports the outcome of loading the configuration.
    /// </summary>
    /// <param name="context">The loaded context, whose configuration result this check judges.</param>
    /// <returns>One informational finding when the configuration loaded, or one error otherwise.</returns>
    public IReadOnlyList<Finding> Run(DoctorContext context)
    {
        if (context.Config.TryGetValue(out SlnfGenConfig? config))
        {
            return [Loaded(context.ConfigPath, config.Filters.Count)];
        }

        context.Config.TryGetError(out Error error);
        return [LoadFailed(context.ConfigPath, error)];
    }

    private static Finding Loaded(string configPath, int filterCount)
    {
        return new Finding(
            Id: FindingId,
            Severity: Severity.Info,
            Message: $"Config '{configPath}' loads with {filterCount} filter(s).");
    }

    private static Finding LoadFailed(string configPath, Error error)
    {
        return new Finding(
            Id: FindingId,
            Severity: Severity.Error,
            Message: $"Config '{configPath}' could not be loaded: {error.Message}",
            Hint: HintFor(error.Code));
    }

    private static string HintFor(ErrorCode code)
    {
        if (code == ErrorCode.ConfigNotFound)
        {
            return "Create the file with 'slnfgen init', or pass the path of an existing configuration file.";
        }

        return "Fix the setting named in the message. 'slnfgen schema' shows the expected format.";
    }
}
