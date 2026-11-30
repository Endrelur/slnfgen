using SlnfGen.Application.Selection;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Doctor;

/// <summary>
/// Reports exclusions that remove a project which a selected project still references, because such a filter may not
/// build.
/// </summary>
internal sealed class ExclusionImpactCheck : IDoctorCheck
{
    private const string FindingId = "DOC041";

    /// <summary>
    /// Reports every broken reference that the exclusions of a filter cause.
    /// </summary>
    /// <param name="context">The loaded context, whose filters this check reads.</param>
    /// <returns>The warnings for broken references, or one informational finding per filter that breaks none.</returns>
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
            onSuccess: result => ExclusionFindings(filter, result),
            onFailure: error => []);
    }

    private static List<Finding> ExclusionFindings(DoctorFilter filter, SelectionResult selection)
    {
        var brokenReferences = selection.Findings
            .Where(finding => string.Equals(
                finding.Id,
                SelectionDiagnostics.ExcludedReferenceId,
                StringComparison.Ordinal))
            .ToList();
        if (brokenReferences.Count == 0)
        {
            brokenReferences.Add(NoneBroken(filter));
        }

        return brokenReferences;
    }

    private static Finding NoneBroken(DoctorFilter filter)
    {
        return new Finding(
            Id: FindingId,
            Severity: Severity.Info,
            Message: $"The exclusions of filter '{filter.Spec.Name}' break no reference.");
    }
}
