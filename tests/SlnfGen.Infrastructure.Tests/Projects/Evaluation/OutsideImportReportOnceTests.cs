using Shouldly;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks that the unreadable files outside the solution that one wildcard import matches are reported once for that import, with
/// their count, in the diagnostics of an evaluation.
/// </summary>
public sealed class OutsideImportReportOnceTests
{
    [Fact]
    public void NoteUnreadImport_TwoUnreadableOutsideFilesOfOneImport_RecordsTheImportOnce()
    {
        var diagnostics = new EvaluationDiagnostics(ProjectPath.From("solution"), new FindingCache());
        var import = new OutsideWildcardImport(Importer: SourceFile.Of(ProjectPath.From("solution/src/A/A.csproj")), Line: 3, Pattern: "outside/*.props", Count: 2);
        diagnostics.HideNames(import, ["outside/one.props", "outside/two.props"]);

        diagnostics.NoteUnreadImport("outside/one.props", 1, "could not be read");
        diagnostics.NoteUnreadImport("outside/two.props", 1, "could not be read");

        diagnostics.Findings
            .Where(finding => finding.Reason.Contains("matches 2 files", StringComparison.Ordinal))
            .Count()
            .ShouldBe(1);
    }
}
