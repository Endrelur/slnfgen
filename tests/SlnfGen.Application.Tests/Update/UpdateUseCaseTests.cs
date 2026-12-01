using NSubstitute;
using Shouldly;
using SlnfGen.Application.Cancellation;
using SlnfGen.Contracts.Files;
using SlnfGen.Contracts.Install;
using SlnfGen.Contracts.Progress;
using SlnfGen.Contracts.Releases;
using SlnfGen.Contracts.Update;
using SlnfGen.Domain.Releases;
using SlnfGen.Domain.Results;
using SlnfGen.Domain.Versions;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Update;

/// <summary>
/// Checks every scenario of <c>slnfgen update</c> against fakes: the outcomes, the order of the checks, and that a failure
/// never replaces the installed executable.
/// </summary>
public sealed class UpdateUseCaseTests
{
    private const long MaxArchiveBytes = 200L * 1024 * 1024;
    private const long MaxExecutableBytes = 300L * 1024 * 1024;

    [Fact]
    public void UpToDate_WhenTheLatestReleaseIsTheRunningVersion()
    {
        var scenario = new UpdateScenario();
        scenario.Checksums = UpdateScenario.ChecksumsFor("0.2.0", "linux-x64");

        UpdateReport report = ResultAssertions.ValueOf(Run(scenario, current: "0.2.0"));

        report.Outcome.ShouldBe(UpdateOutcome.UpToDate);
        report.ReplacedPath.ShouldBeNull();
        scenario.Replacer.DidNotReceiveWithAnyArgs().Replace(default!, default!);
        scenario.Feed.DidNotReceiveWithAnyArgs().DownloadArchive(default!, default!, default, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public void UpToDate_WhenTheLatestStableReleaseIsOlderThanTheRunningVersion()
    {
        var scenario = new UpdateScenario();

        UpdateReport report = ResultAssertions.ValueOf(Run(scenario, current: "0.3.0"));

        report.Outcome.ShouldBe(UpdateOutcome.UpToDate);
        scenario.Replacer.DidNotReceiveWithAnyArgs().Replace(default!, default!);
    }

    [Fact]
    public void UpdateAvailable_WhenCheckingAndANewerReleaseExists_WithoutDownloading()
    {
        var scenario = new UpdateScenario();

        UpdateReport report = ResultAssertions.ValueOf(Run(scenario, current: "0.1.0", checkOnly: true));

        report.Outcome.ShouldBe(UpdateOutcome.UpdateAvailable);
        report.Target.ToString().ShouldBe("0.2.0");
        report.ReplacedPath.ShouldBeNull();
        scenario.Feed.DidNotReceiveWithAnyArgs().DownloadArchive(default!, default!, default, default!, TestContext.Current.CancellationToken);
        scenario.Replacer.DidNotReceiveWithAnyArgs().Replace(default!, default!);
    }

    [Fact]
    public void Updated_DownloadsVerifiesExtractsAndReplacesTheExecutable()
    {
        var scenario = new UpdateScenario();

        UpdateReport report = ResultAssertions.ValueOf(Run(scenario, current: "0.1.0"));

        report.Outcome.ShouldBe(UpdateOutcome.Updated);
        report.ReplacedPath.ShouldBe(UpdateScenario.ExecutablePath);
        scenario.Feed.Received(1).DownloadArchive(
            ReleaseTarget.ForVersion(Parse("0.2.0")),
            "slnfgen-0.2.0-linux-x64.tar.gz",
            MaxArchiveBytes,
            scenario.Progress,
            Arg.Any<CancellationToken>());
        scenario.Extractor.Received(1).ExtractExecutable(
            UpdateScenario.DownloadPath,
            Platform("linux-x64"),
            UpdateScenario.ExecutableDirectory,
            MaxExecutableBytes);
        scenario.Replacer.Received(1).Replace(UpdateScenario.ExecutablePath, UpdateScenario.ExtractedPath);
        scenario.DownloadRemovals.ShouldBe(1);
    }

    [Fact]
    public void Downgraded_WhenAnOlderVersionIsRequested()
    {
        var scenario = new UpdateScenario();
        scenario.Checksums = UpdateScenario.ChecksumsFor("0.1.0", "linux-x64");
        scenario.Probe.ReadVersionOutput(Arg.Any<string>()).Returns(Result.Success("0.1.0"));

        UpdateReport report = ResultAssertions.ValueOf(Run(scenario, current: "0.2.0", target: "0.1.0"));

        report.Outcome.ShouldBe(UpdateOutcome.Downgraded);
        scenario.Replacer.Received(1).Replace(UpdateScenario.ExecutablePath, UpdateScenario.ExtractedPath);
    }

    [Fact]
    public void DowngradeAvailable_WhenCheckingAnOlderRequestedVersion()
    {
        var scenario = new UpdateScenario();
        scenario.Checksums = UpdateScenario.ChecksumsFor("0.1.0", "linux-x64");

        UpdateReport report = ResultAssertions.ValueOf(Run(scenario, current: "0.2.0", target: "0.1.0", checkOnly: true));

        report.Outcome.ShouldBe(UpdateOutcome.DowngradeAvailable);
        scenario.Replacer.DidNotReceiveWithAnyArgs().Replace(default!, default!);
    }

    [Fact]
    public void UpToDate_WhenTheRequestedVersionIsTheRunningVersion()
    {
        var scenario = new UpdateScenario();

        UpdateReport report = ResultAssertions.ValueOf(Run(scenario, current: "0.2.0", target: "0.2.0"));

        report.Outcome.ShouldBe(UpdateOutcome.UpToDate);
    }

    [Fact]
    public void AssetMissing_WhenTheChecksumListHasNoArchiveForThePlatform_AndNothingIsDownloaded()
    {
        var scenario = new UpdateScenario();
        scenario.Checksums = UpdateScenario.ChecksumsFor("0.2.0", "win-x64");

        Error error = ResultAssertions.ErrorOf(Run(scenario, current: "0.1.0"));

        error.Code.ShouldBe(ErrorCode.UpdateAssetMissing);
        scenario.Feed.DidNotReceiveWithAnyArgs().DownloadArchive(default!, default!, default, default!, TestContext.Current.CancellationToken);
        scenario.Replacer.DidNotReceiveWithAnyArgs().Replace(default!, default!);
    }

    [Fact]
    public void AssetMissing_WhenTheRequestedVersionHasNoChecksumEntryForThePlatform()
    {
        var scenario = new UpdateScenario();
        scenario.Checksums = UpdateScenario.ChecksumsFor("0.3.0", "win-x64");

        Error error = ResultAssertions.ErrorOf(Run(scenario, current: "0.2.0", target: "0.3.0"));

        error.Code.ShouldBe(ErrorCode.UpdateAssetMissing);
        scenario.Replacer.DidNotReceiveWithAnyArgs().Replace(default!, default!);
    }

    [Fact]
    public void FeedInvalid_WhenTheArchivesOfOneReleaseDisagreeOnTheVersion()
    {
        var scenario = new UpdateScenario();
        scenario.Checksums = UpdateScenario.ChecksumsFor("0.2.0", "linux-x64")
            + UpdateScenario.ChecksumsFor("0.3.0", "win-x64");

        Error error = ResultAssertions.ErrorOf(Run(scenario, current: "0.1.0"));

        error.Code.ShouldBe(ErrorCode.UpdateFeedInvalid);
        scenario.Replacer.DidNotReceiveWithAnyArgs().Replace(default!, default!);
    }

    [Fact]
    public void FeedInvalid_WhenTheRequestedVersionListsAnotherVersion()
    {
        var scenario = new UpdateScenario();

        Error error = ResultAssertions.ErrorOf(Run(scenario, current: "0.1.0", target: "0.3.0"));

        error.Code.ShouldBe(ErrorCode.UpdateFeedInvalid);
    }

    // A lower requested version must not match a higher listed one: the feed would install a version the user did not ask for.
    [Fact]
    public void FeedInvalid_WhenALowerRequestedVersionIsListedAsAHigherOne_AndNothingIsDownloaded()
    {
        var scenario = new UpdateScenario();

        Error error = ResultAssertions.ErrorOf(Run(scenario, current: "0.3.0", target: "0.1.0"));

        error.Code.ShouldBe(ErrorCode.UpdateFeedInvalid);
        scenario.Feed.DidNotReceiveWithAnyArgs().DownloadArchive(default!, default!, default, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public void ChecksumMismatch_ChangesNothingAndRemovesTheDownload()
    {
        var scenario = new UpdateScenario();
        scenario.Feed.DownloadArchive(
                Arg.Any<ReleaseTarget>(),
                Arg.Any<string>(),
                Arg.Any<long>(),
                Arg.Any<IProgressReporter>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => Result.Success(scenario.ArchiveWithDigest(new string('f', 64))));

        Error error = ResultAssertions.ErrorOf(Run(scenario, current: "0.1.0"));

        error.Code.ShouldBe(ErrorCode.UpdateChecksumMismatch);
        scenario.Extractor.DidNotReceiveWithAnyArgs().ExtractExecutable(default!, default!, default!, default);
        scenario.Replacer.DidNotReceiveWithAnyArgs().Replace(default!, default!);
        scenario.DownloadRemovals.ShouldBe(1);
    }

    [Fact]
    public void NotSelfContained_FailsBeforeAnyNetworkCall()
    {
        var scenario = new UpdateScenario();
        scenario.Inspector.LocateExecutable().Returns(Result.Failure<InstalledExecutable>(new Error(
            Code: ErrorCode.UpdateNotSelfContained,
            Message: "This copy was started with 'dotnet slnfgen.dll'.",
            Path: null)));

        Error error = ResultAssertions.ErrorOf(Run(scenario, current: "0.1.0"));

        error.Code.ShouldBe(ErrorCode.UpdateNotSelfContained);
        scenario.Feed.DidNotReceiveWithAnyArgs().ReadChecksums(default!, default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public void UnsupportedPlatform_FailsBeforeAnyNetworkCall()
    {
        var scenario = new UpdateScenario();
        scenario.Inspector.CurrentPlatform().Returns(Result.Failure<ReleasePlatform>(new Error(
            Code: ErrorCode.UpdateUnsupportedPlatform,
            Message: "There is no slnfgen release build for 'linux-arm64'.",
            Path: null)));

        Error error = ResultAssertions.ErrorOf(Run(scenario, current: "0.1.0"));

        error.Code.ShouldBe(ErrorCode.UpdateUnsupportedPlatform);
        scenario.Feed.DidNotReceiveWithAnyArgs().ReadChecksums(default!, default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public void NotWritable_FailsBeforeTheDownload()
    {
        var scenario = new UpdateScenario();
        scenario.Inspector.CheckWritable(Arg.Any<string>()).Returns(Result.Failure(new Error(
            Code: ErrorCode.UpdateNotWritable,
            Message: "The folder is not writable.",
            Path: UpdateScenario.ExecutableDirectory)));

        Error error = ResultAssertions.ErrorOf(Run(scenario, current: "0.1.0"));

        error.Code.ShouldBe(ErrorCode.UpdateNotWritable);
        scenario.Feed.DidNotReceiveWithAnyArgs().DownloadArchive(default!, default!, default, default!, TestContext.Current.CancellationToken);
        scenario.Replacer.DidNotReceiveWithAnyArgs().Replace(default!, default!);
    }

    [Fact]
    public void NotWritable_DoesNotStopACheck()
    {
        var scenario = new UpdateScenario();
        scenario.Inspector.CheckWritable(Arg.Any<string>()).Returns(Result.Failure(new Error(
            Code: ErrorCode.UpdateNotWritable,
            Message: "The folder is not writable.",
            Path: null)));

        UpdateReport report = ResultAssertions.ValueOf(Run(scenario, current: "0.1.0", checkOnly: true));

        report.Outcome.ShouldBe(UpdateOutcome.UpdateAvailable);
    }

    [Fact]
    public void Probe_RunsTheExtractedFileBeforeTheReplacement()
    {
        var scenario = new UpdateScenario();

        _ = ResultAssertions.ValueOf(Run(scenario, current: "0.1.0"));

        scenario.Probe.Received(1).ReadVersionOutput(UpdateScenario.ExtractedPath);
        scenario.Replacer.Received(1).Replace(UpdateScenario.ExecutablePath, UpdateScenario.ExtractedPath);
    }

    [Fact]
    public void Probe_WhenTheProgramPrintsAnotherVersion_ChangesNothingAndRemovesTheExtractedFile()
    {
        var scenario = new UpdateScenario();
        scenario.Probe.ReadVersionOutput(Arg.Any<string>()).Returns(Result.Success("0.1.0"));

        Error error = ResultAssertions.ErrorOf(Run(scenario, current: "0.1.0"));

        error.Code.ShouldBe(ErrorCode.UpdateArchiveInvalid);
        error.Message.ShouldContain("does not run on this machine");
        error.Message.ShouldContain("instead of 0.2.0");
        scenario.Replacer.DidNotReceiveWithAnyArgs().Replace(default!, default!);
        scenario.ExtractedRemovals.ShouldBe(1);
        scenario.DownloadRemovals.ShouldBe(1);
    }

    [Fact]
    public void Probe_WhenTheProgramDoesNotRun_ChangesNothingAndRemovesTheExtractedFile()
    {
        var scenario = new UpdateScenario();
        scenario.Probe.ReadVersionOutput(Arg.Any<string>()).Returns(Result.Failure<string>(new Error(
            Code: ErrorCode.UpdateArchiveInvalid,
            Message: "Program '/opt/slnfgen/.slnfgen-new.tmp' exited with code 1",
            Path: null)));

        Error error = ResultAssertions.ErrorOf(Run(scenario, current: "0.1.0"));

        error.Code.ShouldBe(ErrorCode.UpdateArchiveInvalid);
        error.Message.ShouldContain("does not run on this machine: Program");
        scenario.Replacer.DidNotReceiveWithAnyArgs().Replace(default!, default!);
        scenario.ExtractedRemovals.ShouldBe(1);
    }

    [Fact]
    public void ReplaceFailure_ReturnsTheFailureAndRemovesTheExtractedFile()
    {
        var scenario = new UpdateScenario();
        scenario.Replacer.Replace(Arg.Any<string>(), Arg.Any<string>()).Returns(Result.Failure(new Error(
            Code: ErrorCode.UpdateReplaceFailed,
            Message: "The new executable could not be moved into place.",
            Path: UpdateScenario.ExecutablePath)));

        Error error = ResultAssertions.ErrorOf(Run(scenario, current: "0.1.0"));

        error.Code.ShouldBe(ErrorCode.UpdateReplaceFailed);
        scenario.ExtractedRemovals.ShouldBe(1);
        scenario.DownloadRemovals.ShouldBe(1);
    }

    [Fact]
    public void ArchiveInvalid_ChangesNothingAndRemovesTheDownload()
    {
        var scenario = new UpdateScenario();
        scenario.Extractor.ExtractExecutable(Arg.Any<string>(), Arg.Any<ReleasePlatform>(), Arg.Any<string>(), Arg.Any<long>())
            .Returns(Result.Failure<TemporaryFile>(new Error(
                Code: ErrorCode.UpdateArchiveInvalid,
                Message: "The archive has no slnfgen executable.",
                Path: null)));

        Error error = ResultAssertions.ErrorOf(Run(scenario, current: "0.1.0"));

        error.Code.ShouldBe(ErrorCode.UpdateArchiveInvalid);
        scenario.Replacer.DidNotReceiveWithAnyArgs().Replace(default!, default!);
        scenario.DownloadRemovals.ShouldBe(1);
    }

    [Fact]
    public void FeedUnreachable_IsReturnedAndNothingIsReplaced()
    {
        var scenario = new UpdateScenario();
        scenario.Feed.ReadChecksums(Arg.Any<ReleaseTarget>(), Arg.Any<long>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<string>(new Error(
                Code: ErrorCode.UpdateFeedUnreachable,
                Message: "The release server answered with HTTP 503.",
                Path: null)));

        Error error = ResultAssertions.ErrorOf(Run(scenario, current: "0.1.0"));

        error.Code.ShouldBe(ErrorCode.UpdateFeedUnreachable);
        scenario.Replacer.DidNotReceiveWithAnyArgs().Replace(default!, default!);
    }

    [Fact]
    public void Cancelled_BeforeAnyWork_ReturnsCancelled()
    {
        var scenario = new UpdateScenario();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();

        Error error = ResultAssertions.ErrorOf(scenario.CreateUseCase().Execute(
            new UpdateRequest(Parse("0.1.0"), TargetVersion: null, CheckOnly: false),
            cancellation.Token));

        error.Code.ShouldBe(ErrorCode.Cancelled);
        scenario.Feed.DidNotReceiveWithAnyArgs().ReadChecksums(default!, default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public void Cancelled_DuringTheDownload_ChangesNothing()
    {
        var scenario = new UpdateScenario();
        scenario.Feed.DownloadArchive(
                Arg.Any<ReleaseTarget>(),
                Arg.Any<string>(),
                Arg.Any<long>(),
                Arg.Any<IProgressReporter>(),
                Arg.Any<CancellationToken>())
            .Returns(Result.Failure<DownloadedArchive>(CancellationErrors.Cancelled()));

        Error error = ResultAssertions.ErrorOf(Run(scenario, current: "0.1.0"));

        error.Code.ShouldBe(ErrorCode.Cancelled);
        scenario.Replacer.DidNotReceiveWithAnyArgs().Replace(default!, default!);
    }

    [Fact]
    public void ReportsTheCheckingPhase()
    {
        var scenario = new UpdateScenario();

        _ = Run(scenario, current: "0.1.0", checkOnly: true);

        scenario.Progress.Received().Start("Checking the release", 1);
    }

    private static Result<UpdateReport> Run(
        UpdateScenario scenario,
        string current,
        string? target = null,
        bool checkOnly = false)
    {
        SemanticVersion? requested = target is null ? null : Parse(target);
        var request = new UpdateRequest(Parse(current), requested, checkOnly);
        return scenario.CreateUseCase().Execute(request, CancellationToken.None);
    }

    private static SemanticVersion Parse(string text)
    {
        return ResultAssertions.ValueOf(SemanticVersion.Parse(text));
    }

    private static ReleasePlatform Platform(string rid)
    {
        return ResultAssertions.ValueOf(ReleasePlatform.Find(rid));
    }
}
