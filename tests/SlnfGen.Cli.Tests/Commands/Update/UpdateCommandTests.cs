using Shouldly;
using SlnfGen.Cli.Composition;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.Contracts.Update;
using SlnfGen.Domain.Results;
using SlnfGen.Domain.Versions;
using SlnfGen.TestSupport;
using System.Text.Json;
using Xunit;

namespace SlnfGen.Cli.Tests.Commands.Update;

/// <summary>
/// Checks the update command: the request it builds, the line it prints for each outcome, the JSON it writes, the exit
/// codes, and the usage errors. The running version is the version of the test build, which is 0.1.0.
/// </summary>
public sealed class UpdateCommandTests
{
    private const string CurrentVersion = "0.1.0";

    [Fact]
    public void Update_WithoutArguments_RequestsTheLatestReleaseToInstall()
    {
        var host = CliTestHost.WithSubstitutes();

        host.Run("update");

        UpdateRequest request = host.UseCases.Update.ReceivedRequest();
        request.TargetVersion.ShouldBeNull();
        request.CheckOnly.ShouldBeFalse();
        request.CurrentVersion.ToString().ShouldBe(CurrentVersion);
    }

    [Fact]
    public void Update_WithCheckAndVersion_PassesBothToTheUseCase()
    {
        var host = CliTestHost.WithSubstitutes();

        host.Run("update", "--check", "--version", "0.2.0");

        UpdateRequest request = host.UseCases.Update.ReceivedRequest();
        request.TargetVersion.ShouldNotBeNull().ToString().ShouldBe("0.2.0");
        request.CheckOnly.ShouldBeTrue();
    }

    [Fact]
    public void Update_CheckWithoutVersion_RequestsCheckOnlyAndExitsWithOne()
    {
        var host = CliTestHost.WithSubstitutes();
        host.UseCases.Update.Returns(Result.Success(Report(UpdateOutcome.UpdateAvailable, target: "0.2.0")));

        CliRunResult result = host.Run("update", "--check");

        UpdateRequest request = host.UseCases.Update.ReceivedRequest();
        request.TargetVersion.ShouldBeNull();
        request.CheckOnly.ShouldBeTrue();
        result.ExitCode.ShouldBe(ExitCodes.UpdateAvailable);
    }

    [Fact]
    public void Update_UpToDate_PrintsOneLineAndExitsWithZero()
    {
        var host = CliTestHost.WithSubstitutes();
        host.UseCases.Update.Returns(Result.Success(Report(UpdateOutcome.UpToDate, target: CurrentVersion)));

        CliRunResult result = host.Run("update");

        result.ExitCode.ShouldBe(0);
        result.Output.ShouldContain("slnfgen 0.1.0 is up to date.");
    }

    [Fact]
    public void Update_CheckWithANewerRelease_PrintsBothVersionsAndExitsWithOne()
    {
        var host = CliTestHost.WithSubstitutes();
        host.UseCases.Update.Returns(Result.Success(Report(UpdateOutcome.UpdateAvailable, target: "0.2.0")));

        CliRunResult result = host.Run("update", "--check");

        result.ExitCode.ShouldBe(ExitCodes.UpdateAvailable);
        result.Output.ShouldContain("slnfgen 0.1.0 -> 0.2.0 available. Run 'slnfgen update' to install it.");
    }

    [Fact]
    public void Update_CheckOfAnOlderRequestedVersion_SuggestsTheVersionOption()
    {
        var host = CliTestHost.WithSubstitutes();
        host.UseCases.Update.Returns(Result.Success(Report(UpdateOutcome.DowngradeAvailable, target: "0.0.9")));

        CliRunResult result = host.Run("update", "--check", "--version", "0.0.9");

        result.ExitCode.ShouldBe(ExitCodes.UpdateAvailable);
        result.Output.ShouldContain("slnfgen 0.1.0 -> 0.0.9 available. Run 'slnfgen update --version 0.0.9' to install it.");
    }

    [Fact]
    public void Update_NewerRelease_InstallsAndPrintsTheUpdatedLine()
    {
        var host = CliTestHost.WithSubstitutes();
        host.UseCases.Update.Returns(Result.Success(Report(UpdateOutcome.Updated, target: "0.2.0", path: "/home/u/bin/slnfgen")));

        CliRunResult result = host.Run("update");

        result.ExitCode.ShouldBe(0);
        result.Output.ShouldContain("Updated slnfgen 0.1.0 -> 0.2.0 (/home/u/bin/slnfgen).");
    }

    [Fact]
    public void Update_Downgrade_PrintsTheDowngradedLine()
    {
        var host = CliTestHost.WithSubstitutes();
        host.UseCases.Update.Returns(Result.Success(Report(UpdateOutcome.Downgraded, target: "0.0.9", path: "/bin/slnfgen")));

        CliRunResult result = host.Run("update", "--version", "0.0.9");

        result.ExitCode.ShouldBe(0);
        result.Output.ShouldContain("Downgraded slnfgen 0.1.0 -> 0.0.9 (/bin/slnfgen).");
    }

    [Fact]
    public void Update_WithFormatJson_WritesOneDocumentWithTheReport()
    {
        var host = CliTestHost.WithSubstitutes();
        host.UseCases.Update.Returns(Result.Success(Report(UpdateOutcome.UpdateAvailable, target: "0.2.0")));

        CliRunResult result = host.Run("update", "--check", "--format", "json");

        result.ExitCode.ShouldBe(ExitCodes.UpdateAvailable);
        using var document = JsonDocument.Parse(host.RawOutput.Text);
        document.RootElement.GetProperty("current").GetString().ShouldBe("0.1.0");
        document.RootElement.GetProperty("latest").GetString().ShouldBe("0.2.0");
        document.RootElement.GetProperty("outcome").GetString().ShouldBe("updateavailable");
        document.RootElement.GetProperty("path").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public void Update_WhenTheUseCaseFails_ExitsWithSixAndShowsTheMessage()
    {
        var host = CliTestHost.WithSubstitutes();
        host.UseCases.Update.Returns(Result.Failure<UpdateReport>(new Error(
            Code: ErrorCode.UpdateChecksumMismatch,
            Message: "The download of slnfgen-0.2.0-linux-x64.tar.gz does not match its SHA-256 digest in SHA256SUMS.",
            Path: null)));

        CliRunResult result = host.Run("update");

        result.ExitCode.ShouldBe(ExitCodes.UpdateFailed);
        result.Output.ShouldContain("does not match its SHA-256 digest");
    }

    [Fact]
    public async Task Update_WhenCancelled_PrintsNothingAndExitsWithTheCancelCode()
    {
        var host = CliTestHost.WithSubstitutes();
        host.UseCases.Update.Returns(Result.Failure<UpdateReport>(new Error(Code: ErrorCode.Cancelled, Message: "Cancelled", Path: null)));
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        CliRunResult result = await host.RunAsync(cancellation.Token, "update");

        result.ExitCode.ShouldBe(ExitCodes.Cancelled);
        result.Output.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("bad")]
    [InlineData("1.2")]
    [InlineData("0.2.0.1")]
    public void Update_WithAVersionThatIsNotAVersion_IsAUsageErrorAndNothingIsRun(string version)
    {
        var host = CliTestHost.WithSubstitutes();

        CliRunResult result = host.Run("update", "--version", version);

        result.ExitCode.ShouldBe(ExitCodes.ConfigError);
        result.Output.ShouldContain($"'{version}' is not a version");
        host.UseCases.Update.AssertNotCalled();
    }

    [Fact]
    public void Update_WithVerboseAndQuiet_FailsValidationBeforeTheUseCaseRuns()
    {
        var host = CliTestHost.WithSubstitutes();

        CliRunResult result = host.Run("update", "-v", "-q");

        result.ExitCode.ShouldBe(ExitCodes.ConfigError);
        result.Output.ShouldContain("--verbose and --quiet cannot be used together");
        host.UseCases.Update.AssertNotCalled();
    }

    [Fact]
    public void Update_OnARunThatIsNotAReleaseBinary_ExitsWithSixWithoutAnyNetworkCall()
    {
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("update");

        result.ExitCode.ShouldBe(ExitCodes.UpdateFailed);
        result.Output.ShouldContain("This copy");
        result.Output.ShouldNotContain("Unexpected");
    }

    [Fact]
    public void Update_Help_ListsTheOptions()
    {
        var host = CliTestHost.WithSubstitutes();

        CliRunResult result = host.Run("update", "--help");

        result.ExitCode.ShouldBe(0);
        result.Output.ShouldContain("--check");
        result.Output.ShouldContain("--version");
    }

    private static UpdateReport Report(UpdateOutcome outcome, string target, string? path = null)
    {
        return new UpdateReport(
            Current: ResultAssertions.ValueOf(SemanticVersion.Parse(CurrentVersion)),
            Target: ResultAssertions.ValueOf(SemanticVersion.Parse(target)),
            Outcome: outcome,
            ReplacedPath: path);
    }
}
