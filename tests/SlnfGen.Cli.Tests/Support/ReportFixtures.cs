using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Builds the reports and findings that the command tests return from the use case substitutes, so that each test states
/// only the part it checks.
/// </summary>
internal static class ReportFixtures
{
    /// <summary>
    /// Creates a generate report with no filters and no findings.
    /// </summary>
    /// <returns>The empty report.</returns>
    public static GenerationReport EmptyGeneration()
    {
        return new GenerationReport(Filters: [], Findings: [], HasDrift: false);
    }

    /// <summary>
    /// Creates a doctor report with no findings.
    /// </summary>
    /// <returns>The empty report.</returns>
    public static DoctorReport EmptyDoctor()
    {
        return new DoctorReport(Findings: []);
    }

    /// <summary>
    /// Creates the outcome of one filter.
    /// </summary>
    /// <param name="name">The filter name.</param>
    /// <param name="kind">Whether the file is new, unchanged or changed.</param>
    /// <param name="written">What the write did, or null for a preview.</param>
    /// <param name="added">The projects the filter adds, as written in the solution.</param>
    /// <param name="removed">The projects the filter removes, as written in the solution.</param>
    /// <param name="outputPath">The path of the filter file, or null for a short default.</param>
    /// <returns>The outcome.</returns>
    public static FilterOutcome Outcome(
        string name,
        FilterChangeKind kind,
        WriteOutcome? written,
        IReadOnlyList<string>? added = null,
        IReadOnlyList<string>? removed = null,
        string? outputPath = null)
    {
        var diff = new FilterDiff(
            Kind: kind,
            Added: ToPaths(added),
            Removed: ToPaths(removed),
            SolutionPathChanged: false);
        return new FilterOutcome(
            FilterName: name,
            OutputPath: outputPath ?? Path.Combine("filters", name + ".slnf"),
            ProjectCount: 3,
            Diff: diff,
            Written: written);
    }

    /// <summary>
    /// Creates a finding with a hint.
    /// </summary>
    /// <param name="id">The stable identifier.</param>
    /// <param name="severity">How serious the finding is.</param>
    /// <param name="message">What was found.</param>
    /// <returns>The finding.</returns>
    public static Finding FindingWithHint(string id, Severity severity, string message)
    {
        return new Finding(Id: id, Severity: severity, Message: message, Hint: "Fix it.");
    }

    private static List<ProjectPath> ToPaths(IReadOnlyList<string>? paths)
    {
        return (paths ?? []).Select(ProjectPath.From).ToList();
    }

    /// <summary>
    /// Creates a generate report that holds the given filter outcomes, with no findings and drift when any filter changes.
    /// </summary>
    /// <param name="outcome">The outcome of the one filter.</param>
    /// <returns>The report.</returns>
    public static GenerationReport Single(FilterOutcome outcome)
    {
        bool hasDrift = outcome.Diff.Kind != FilterChangeKind.Unchanged;
        return new GenerationReport(Filters: [outcome], Findings: [], HasDrift: hasDrift);
    }

    /// <summary>
    /// Creates a successful generate result whose one filter has the given project added.
    /// </summary>
    /// <param name="addedProject">The project path the filter gains.</param>
    /// <returns>The result.</returns>
    public static Domain.Results.Result<GenerationReport> SuccessAddingProject(string addedProject)
    {
        return Domain.Results.Result.Success(Single(Outcome("wide", FilterChangeKind.Changed, written: null, added: [addedProject])));
    }

    /// <summary>
    /// Creates a generate report with one changed and written filter, and one warning that carries a hint.
    /// </summary>
    /// <returns>The report.</returns>
    public static GenerationReport ChangedWithWarning()
    {
        FilterOutcome outcome = Outcome(
            "backend",
            FilterChangeKind.Changed,
            WriteOutcome.Written,
            added: ["src/A/A.csproj"],
            removed: ["src/B/B.csproj"]);
        Finding finding = FindingWithHint("GEN001", Severity.Warning, "A reference leaves the solution.");
        return new GenerationReport(Filters: [outcome], Findings: [finding], HasDrift: true);
    }
}
