using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Doctor;

/// <summary>
/// Reports whether each solution that the filters use exists and can be read.
/// </summary>
internal sealed class SolutionCheck : IDoctorCheck
{
    private const string FindingId = "DOC020";

    /// <summary>
    /// Reports the outcome of reading each solution.
    /// </summary>
    /// <param name="context">The loaded context, whose solutions this check judges.</param>
    /// <returns>One informational finding per readable solution and one error per unreadable one.</returns>
    public IReadOnlyList<Finding> Run(DoctorContext context)
    {
        List<Finding> findings = [];
        foreach (DoctorSolution solution in context.Solutions)
        {
            findings.Add(ReadResult(solution));
        }

        return findings;
    }

    private static Finding ReadResult(DoctorSolution solution)
    {
        if (solution.Model.TryGetValue(out SolutionModel? model))
        {
            return new Finding(
                Id: FindingId,
                Severity: Severity.Info,
                Message: $"Solution '{solution.SolutionPath}' loads with {model.Projects.Count} project(s).");
        }

        solution.Model.TryGetError(out Error error);
        return new Finding(
            Id: FindingId,
            Severity: Severity.Error,
            Message: $"Solution '{solution.SolutionPath}' could not be read: {error.Message}",
            Hint: HintFor(error.Code));
    }

    private static string HintFor(ErrorCode code)
    {
        if (code == ErrorCode.SolutionNotFound)
        {
            return "Fix the 'solution' path in the configuration. "
                + "Relative paths resolve from the configuration folder.";
        }

        return "Check that the file is a valid .sln or .slnx file, or regenerate it.";
    }
}
