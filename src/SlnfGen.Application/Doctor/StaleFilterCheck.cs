using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Doctor;

/// <summary>
/// Reports filter files on disk that list projects which the solution no longer contains. A filter file that does not
/// exist yet is not a problem, because generation creates it.
/// </summary>
internal sealed class StaleFilterCheck : IDoctorCheck
{
    private const string FindingId = "DOC043";

    /// <summary>
    /// Compares the filter file of every filter whose solution could be read with that solution's projects.
    /// </summary>
    /// <param name="context">The loaded context, whose filter files and solutions this check reads.</param>
    /// <returns>One finding per filter, which is a warning for a stale or unreadable file and information otherwise.</returns>
    public IReadOnlyList<Finding> Run(DoctorContext context)
    {
        List<Finding> findings = [];
        foreach (DoctorSolution solution in context.Solutions)
        {
            if (solution.Model.TryGetValue(out SolutionModel? model))
            {
                findings.AddRange(solution.Filters.Select(filter => CheckFilter(filter, model)));
            }
        }

        return findings;
    }

    private static Finding CheckFilter(DoctorFilter filter, SolutionModel model)
    {
        if (filter.ExistingFilter.TryGetValue(out SolutionFilter? existing))
        {
            return CompareWithSolution(filter.OutputPath, existing, model);
        }

        filter.ExistingFilter.TryGetError(out Error error);
        if (error.Code == ErrorCode.FilterNotFound)
        {
            return NoFileYet(filter.OutputPath);
        }

        return Unreadable(filter.OutputPath, error);
    }

    private static Finding CompareWithSolution(string outputPath, SolutionFilter existing, SolutionModel model)
    {
        var removedProjects = existing.Projects.Where(project => !model.Projects.Contains(project)).ToList();
        if (removedProjects.Count == 0)
        {
            return UpToDate(outputPath);
        }

        return Stale(outputPath, removedProjects);
    }

    private static Finding NoFileYet(string outputPath)
    {
        return new Finding(
            Id: FindingId,
            Severity: Severity.Info,
            Message: $"Filter file '{outputPath}' does not exist yet. Generate creates it.");
    }

    private static Finding UpToDate(string outputPath)
    {
        return new Finding(
            Id: FindingId,
            Severity: Severity.Info,
            Message: $"Filter file '{outputPath}' lists only projects of its solution.");
    }

    private static Finding Stale(string outputPath, List<ProjectPath> removedProjects)
    {
        string names = string.Join(", ", removedProjects.Select(project => $"'{project}'"));
        return new Finding(
            Id: FindingId,
            Severity: Severity.Warning,
            Message: $"Filter file '{outputPath}' lists projects that are no longer in the solution: {names}.",
            Hint: "Generate the filter again to remove them.");
    }

    private static Finding Unreadable(string outputPath, Error error)
    {
        return new Finding(
            Id: FindingId,
            Severity: Severity.Warning,
            Message: $"Filter file '{outputPath}' could not be read: {error.Message}",
            Hint: "Generating the filter replaces the file.");
    }
}
