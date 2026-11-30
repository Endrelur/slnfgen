using SlnfGen.Application.Selection;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Doctor;

/// <summary>
/// Reports include and exclude patterns that match no project. Generation only warns about them; doctor treats them as
/// errors, because a filter built from a misspelt pattern is wrong.
/// </summary>
internal sealed class FilterPatternsCheck : IDoctorCheck
{
    private const string FindingId = "DOC040";

    /// <summary>
    /// Reports every pattern that matches nothing, and confirms the filters whose patterns all match.
    /// </summary>
    /// <param name="context">The loaded context, whose filters this check reads.</param>
    /// <returns>One error per unmatched pattern or failed selection, or one informational finding per clean
    /// filter.</returns>
    public IReadOnlyList<Finding> Run(DoctorContext context)
    {
        List<Finding> findings = [];
        foreach (DoctorFilter filter in DoctorFilters.AllOf(context))
        {
            if (filter.Selection is not null)
            {
                findings.AddRange(CheckSelection(filter, filter.Selection));
            }
        }

        return findings;
    }

    private static List<Finding> CheckSelection(DoctorFilter filter, Result<SelectionResult> selection)
    {
        return selection.Match<List<Finding>>(
            onSuccess: result => PatternFindings(filter, result),
            onFailure: error => [SelectionFailed(filter, error)]);
    }

    private static List<Finding> PatternFindings(DoctorFilter filter, SelectionResult selection)
    {
        var unmatched = selection.Findings
            .Where(finding => string.Equals(finding.Id, SelectionDiagnostics.UnmatchedRuleId, StringComparison.Ordinal))
            .Select(finding => finding with { Severity = Severity.Error })
            .ToList();
        if (unmatched.Count == 0)
        {
            unmatched.Add(AllMatch(filter));
        }

        return unmatched;
    }

    private static Finding AllMatch(DoctorFilter filter)
    {
        return new Finding(
            Id: FindingId,
            Severity: Severity.Info,
            Message: $"Every pattern of filter '{filter.Spec.Name}' matches a project.");
    }

    private static Finding SelectionFailed(DoctorFilter filter, Error error)
    {
        return new Finding(
            Id: FindingId,
            Severity: Severity.Error,
            Message: $"Filter '{filter.Spec.Name}' could not be resolved: {error.Message}",
            Hint: "Fix the include and exclude rules of this filter in the configuration.");
    }
}
