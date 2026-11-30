using SlnfGen.Domain.Findings;

namespace SlnfGen.Contracts.Doctor;

/// <summary>
/// One check that doctor runs. Each check looks at one area of the loaded context and reports what it found.
/// </summary>
public interface IDoctorCheck
{
    /// <summary>
    /// Runs the check against the loaded context.
    /// </summary>
    /// <param name="context">What doctor loaded from the configuration, solutions and filter files.</param>
    /// <returns>The findings of the check. Empty when the check has nothing to judge.</returns>
    IReadOnlyList<Finding> Run(DoctorContext context);
}
