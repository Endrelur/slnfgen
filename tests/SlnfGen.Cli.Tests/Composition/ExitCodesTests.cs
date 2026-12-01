using Shouldly;
using SlnfGen.Cli.Composition;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Generate;
using SlnfGen.Contracts.Update;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Results;
using SlnfGen.Domain.Versions;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Cli.Tests.Composition;

/// <summary>
/// Checks the mapping from failure categories and report contents to exit codes, against the table in the specification.
/// </summary>
public sealed class ExitCodesTests
{
    [Theory]
    [InlineData(ErrorCode.ConfigNotFound, 2)]
    [InlineData(ErrorCode.ConfigInvalid, 2)]
    [InlineData(ErrorCode.InvalidArgument, 2)]
    [InlineData(ErrorCode.SolutionNotFound, 4)]
    [InlineData(ErrorCode.SolutionUnreadable, 4)]
    [InlineData(ErrorCode.ProjectUnreadable, 4)]
    [InlineData(ErrorCode.FilterNotFound, 4)]
    [InlineData(ErrorCode.FilterUnreadable, 4)]
    [InlineData(ErrorCode.OutputWriteFailed, 5)]
    [InlineData(ErrorCode.Unexpected, 70)]
    [InlineData(ErrorCode.Cancelled, 130)]
    [InlineData(ErrorCode.UpdateFeedUnreachable, 6)]
    [InlineData(ErrorCode.UpdateAssetMissing, 6)]
    [InlineData(ErrorCode.UpdateChecksumMismatch, 6)]
    [InlineData(ErrorCode.UpdateNotSelfContained, 6)]
    [InlineData(ErrorCode.UpdateNotWritable, 6)]
    [InlineData(ErrorCode.UpdateReplaceFailed, 6)]
    [InlineData(ErrorCode.UpdateUnsupportedPlatform, 6)]
    [InlineData(ErrorCode.UpdateArchiveInvalid, 6)]
    [InlineData(ErrorCode.UpdateFeedInvalid, 6)]
    public void ForError_MapsEachCategoryToItsExitCode(ErrorCode code, int expectedExitCode)
    {
        ExitCodes.ForError(code).ShouldBe(expectedExitCode);
    }

    [Fact]
    public void ForGenerateReport_WithAnErrorFinding_ExitsWithInputErrorEvenWhenCheckingDrift()
    {
        GenerationReport report = Report(hasDrift: true, Severity.Error);

        ExitCodes.ForGenerateReport(report, checkOnly: true).ShouldBe(ExitCodes.InputError);
    }

    [Fact]
    public void ForGenerateReport_WithDriftWhenChecking_ExitsWithDrift()
    {
        GenerationReport report = Report(hasDrift: true, Severity.Warning);

        ExitCodes.ForGenerateReport(report, checkOnly: true).ShouldBe(ExitCodes.Drift);
    }

    [Fact]
    public void ForGenerateReport_WithDriftWhenWriting_ExitsWithSuccess()
    {
        GenerationReport report = Report(hasDrift: true, Severity.Warning);

        ExitCodes.ForGenerateReport(report, checkOnly: false).ShouldBe(ExitCodes.Success);
    }

    [Fact]
    public void ForGenerateReport_WithoutDriftOrErrors_ExitsWithSuccess()
    {
        GenerationReport report = Report(hasDrift: false, Severity.Info);

        ExitCodes.ForGenerateReport(report, checkOnly: true).ShouldBe(ExitCodes.Success);
    }

    [Fact]
    public void ForDoctorReport_WithAnError_ExitsWithDoctorErrors()
    {
        var report = new DoctorReport([new Finding("SOL001", Severity.Error, "Missing.", Hint: null)]);

        ExitCodes.ForDoctorReport(report).ShouldBe(ExitCodes.DoctorErrors);
    }

    [Fact]
    public void ForDoctorReport_WithWarningsOnly_ExitsWithSuccess()
    {
        var report = new DoctorReport([new Finding("CFG002", Severity.Warning, "Matches nothing.", Hint: null)]);

        ExitCodes.ForDoctorReport(report).ShouldBe(ExitCodes.Success);
    }

    private static GenerationReport Report(bool hasDrift, Severity findingSeverity)
    {
        var finding = new Finding("GEN001", findingSeverity, "A finding.", Hint: null);
        List<FilterOutcome> filters = hasDrift
            ? [new FilterOutcome("backend", "backend.slnf", 2, new FilterDiff(FilterChangeKind.Changed, [], [], SolutionPathChanged: false), WriteOutcome.Unchanged)]
            : [];
        return new GenerationReport(Filters: filters, Findings: [finding], HasDrift: hasDrift);
    }

    [Fact]
    public void ForError_Cancelled_ExitsWith130()
    {
        ExitCodes.ForError(ErrorCode.Cancelled).ShouldBe(ExitCodes.Cancelled);
        ExitCodes.Cancelled.ShouldBe(130);
    }

    [Theory]
    [InlineData(UpdateOutcome.UpdateAvailable, true, 1)]
    [InlineData(UpdateOutcome.DowngradeAvailable, true, 1)]
    [InlineData(UpdateOutcome.UpToDate, true, 0)]
    [InlineData(UpdateOutcome.UpdateAvailable, false, 0)]
    [InlineData(UpdateOutcome.Updated, false, 0)]
    [InlineData(UpdateOutcome.Downgraded, false, 0)]
    public void ForUpdateReport_OnlyACheckThatFindsARelease_ExitsWithUpdateAvailable(
        UpdateOutcome outcome,
        bool checkOnly,
        int expectedExitCode)
    {
        var report = new UpdateReport(
            Current: ResultAssertions.ValueOf(SemanticVersion.Parse("0.1.0")),
            Target: ResultAssertions.ValueOf(SemanticVersion.Parse("0.2.0")),
            Outcome: outcome,
            ReplacedPath: null);

        ExitCodes.ForUpdateReport(report, checkOnly).ShouldBe(expectedExitCode);
    }

    [Theory]
    [InlineData(ErrorCode.UpdateFeedUnreachable)]
    [InlineData(ErrorCode.UpdateAssetMissing)]
    [InlineData(ErrorCode.UpdateChecksumMismatch)]
    [InlineData(ErrorCode.UpdateNotSelfContained)]
    [InlineData(ErrorCode.UpdateNotWritable)]
    [InlineData(ErrorCode.UpdateReplaceFailed)]
    [InlineData(ErrorCode.UpdateUnsupportedPlatform)]
    [InlineData(ErrorCode.UpdateArchiveInvalid)]
    [InlineData(ErrorCode.UpdateFeedInvalid)]
    public void ForError_EveryUpdateFailure_ExitsWithUpdateFailed(ErrorCode code)
    {
        ExitCodes.ForError(code).ShouldBe(ExitCodes.UpdateFailed);
    }
}
