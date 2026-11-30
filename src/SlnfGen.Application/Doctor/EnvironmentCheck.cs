using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Environment;
using SlnfGen.Domain.Findings;

namespace SlnfGen.Application.Doctor;

/// <summary>
/// Reports the runtime, whether the dotnet SDK is installed, and whether output is an interactive terminal, so that the
/// user knows what the tool can show and what the generated filters need.
/// </summary>
internal sealed class EnvironmentCheck(IEnvironmentProbe environmentProbe) : IDoctorCheck
{
    private const string FindingId = "DOC001";

    /// <summary>
    /// Reports the runtime, the SDK and the terminal.
    /// </summary>
    /// <param name="context">The loaded context, which this check does not read.</param>
    /// <returns>One finding for each of the three observations.</returns>
    public IReadOnlyList<Finding> Run(DoctorContext context)
    {
        return
        [
            RuntimeFinding(),
            SdkFinding(),
            TerminalFinding(),
        ];
    }

    private Finding RuntimeFinding()
    {
        return Info($"Running on {environmentProbe.RuntimeDescription}.");
    }

    private Finding SdkFinding()
    {
        if (environmentProbe.IsDotnetSdkAvailable())
        {
            return Info("The dotnet SDK is installed.");
        }

        return new Finding(
            Id: FindingId,
            Severity: Severity.Warning,
            Message: "The dotnet SDK was not found.",
            Hint: "slnfgen runs without the SDK, but building the generated filters needs it. "
                + "Install it from https://dot.net.");
    }

    private Finding TerminalFinding()
    {
        if (environmentProbe.IsInteractiveTerminal)
        {
            return Info("Output is a terminal, so animations are on.");
        }

        return Info("Output is not a terminal, so animations are off.");
    }

    private static Finding Info(string message)
    {
        return new Finding(Id: FindingId, Severity: Severity.Info, Message: message);
    }
}
