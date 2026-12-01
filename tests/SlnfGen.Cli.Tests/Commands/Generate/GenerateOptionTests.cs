using Shouldly;
using SlnfGen.Cli.Commands.Generate;
using SlnfGen.Cli.Composition;
using SlnfGen.Cli.Rendering;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.Contracts.Generate;

using Xunit;

namespace SlnfGen.Cli.Tests.Commands.Generate;

/// <summary>
/// Checks that each generate option reaches the request the use case receives, and that invalid combinations stop the run
/// before the use case is called.
/// </summary>
public sealed class GenerateOptionTests
{
    [Fact]
    public void Generate_WithoutArguments_UsesSlnfgenJsonInTheCurrentDirectory()
    {
        var host = CliTestHost.WithSubstitutes();

        host.Run("generate");

        host.UseCases.Generate.ReceivedRequest().ConfigPath.ShouldBe("slnfgen.json");
    }

    [Fact]
    public void Generate_WithAConfigArgument_UsesThatPath()
    {
        var host = CliTestHost.WithSubstitutes();

        host.Run("generate", "configs/backend.json");

        host.UseCases.Generate.ReceivedRequest().ConfigPath.ShouldBe("configs/backend.json");
    }

    [Fact]
    public void Generate_WithoutOptions_WritesAndDoesNotShowTheDiff()
    {
        var host = CliTestHost.WithSubstitutes();

        host.Run("generate");

        GenerateRequest request = host.UseCases.Generate.ReceivedRequest();
        request.DryRun.ShouldBeFalse();
        request.ShowDiff.ShouldBeFalse();
        request.CheckOnly.ShouldBeFalse();
    }

    [Fact]
    public void Generate_WithDryRun_DoesNotWriteAndDoesNotShowTheDiff()
    {
        var host = CliTestHost.WithSubstitutes();

        host.Run("generate", "--dry-run");

        GenerateRequest request = host.UseCases.Generate.ReceivedRequest();
        request.DryRun.ShouldBeTrue();
        request.ShowDiff.ShouldBeFalse();
        request.CheckOnly.ShouldBeFalse();
    }

    [Fact]
    public void Generate_WithDiff_ShowsTheDiffAndStillWrites()
    {
        var host = CliTestHost.WithSubstitutes();

        host.Run("generate", "--diff");

        GenerateRequest request = host.UseCases.Generate.ReceivedRequest();
        request.ShowDiff.ShouldBeTrue();
        request.DryRun.ShouldBeFalse();
    }

    [Fact]
    public void Generate_WithCheck_SetsCheckOnlyAndDiff()
    {
        var host = CliTestHost.WithSubstitutes();

        host.Run("generate", "--check");

        GenerateRequest request = host.UseCases.Generate.ReceivedRequest();
        request.CheckOnly.ShouldBeTrue();
        request.ShowDiff.ShouldBeTrue();
    }

    [Fact]
    public void Generate_Help_DescribesCheckAsImplyingDiffAndNeverWriting()
    {
        CliRunResult result = CliTestHost.WithSubstitutes().Run("generate", "--help");

        result.Output.ShouldContain("Implies --diff");
        result.Output.ShouldNotContain("Implies --dry-run");
    }

    [Fact]
    public void Generate_WithoutParallelFlag_ReadsOnOneThread()
    {
        var host = CliTestHost.WithSubstitutes();

        host.Run("generate");

        host.UseCases.Generate.ReceivedRequest().Parallelism.ShouldBe(1);
    }

    [Fact]
    public void Generate_WithBareParallel_UsesTheProcessorCount()
    {
        var host = CliTestHost.WithSubstitutes();
        host.Environment.ProcessorCount = 12;

        host.Run("generate", "--parallel");

        host.UseCases.Generate.ReceivedRequest().Parallelism.ShouldBe(12);
    }

    [Fact]
    public void Generate_WithParallelZero_UsesTheProcessorCount()
    {
        var host = CliTestHost.WithSubstitutes();
        host.Environment.ProcessorCount = 12;

        host.Run("generate", "--parallel", "0");

        host.UseCases.Generate.ReceivedRequest().Parallelism.ShouldBe(12);
    }

    [Fact]
    public void Generate_WithParallelAndANumber_UsesThatNumber()
    {
        var host = CliTestHost.WithSubstitutes();

        host.Run("generate", "--parallel", "4");

        host.UseCases.Generate.ReceivedRequest().Parallelism.ShouldBe(4);
    }

    [Fact]
    public void Generate_WithANegativeParallelNumber_ExitsWithTwoAndSaysItCannotBeNegative()
    {
        var host = CliTestHost.WithSubstitutes();

        CliRunResult result = host.Run("generate", "--parallel", "-3");

        result.ExitCode.ShouldBe(ExitCodes.ConfigError);
        result.Output.ShouldContain("--parallel cannot be negative");
        host.UseCases.Generate.AssertNotCalled();
    }

    [Fact]
    public void Generate_WithANonNumericParallel_ExitsWithTwoAndNamesTheExpectedForm()
    {
        var host = CliTestHost.WithSubstitutes();

        CliRunResult result = host.Run("generate", "--parallel", "abc");

        result.ExitCode.ShouldBe(ExitCodes.ConfigError);
        result.Output.ShouldContain("--parallel expects a whole number, for example --parallel 4");
        result.Output.ShouldNotContain("Failed to convert");
        host.UseCases.Generate.AssertNotCalled();
    }

    [Fact]
    public void Generate_Help_DescribesZeroAndNoNumberAsTheProcessorCount()
    {
        CliRunResult result = CliTestHost.WithSubstitutes().Run("generate", "--help");

        result.Output.ShouldContain("0 or no number = processor count");
    }

    [Fact]
    public void Generate_WithVerboseAndQuiet_FailsValidationBeforeTheUseCaseRuns()
    {
        var host = CliTestHost.WithSubstitutes();

        CliRunResult result = host.Run("generate", "--verbose", "--quiet");

        result.ExitCode.ShouldBe(ExitCodes.ConfigError);
        result.Output.ShouldContain("--verbose and --quiet cannot be used together");
        host.UseCases.Generate.AssertNotCalled();
    }

    [Fact]
    public void Generate_WithFormatJson_ParsesTheJsonFormat()
    {
        var host = CliTestHost.WithSubstitutes();

        CliRunResult result = host.Run("generate", "--format", "json");

        result.Settings.ShouldBeOfType<GenerateSettings>().Format.ShouldBe(OutputFormat.Json);
    }

    [Fact]
    public void Generate_WithAnUnknownFormat_FailsValidation()
    {
        var host = CliTestHost.WithSubstitutes();

        ExitCodeAssertions.Fail(host.Run("generate", "--format", "xml"));
    }

    [Fact]
    public void Generate_WithNoAnimation_SetsTheFlag()
    {
        var host = CliTestHost.WithSubstitutes();

        CliRunResult result = host.Run("generate", "--no-animation");

        result.Settings.ShouldBeOfType<GenerateSettings>().NoAnimation.ShouldBeTrue();
    }

    [Fact]
    public void Generate_WithAnUnknownOption_FailsAndNamesTheOption()
    {
        var host = CliTestHost.WithSubstitutes();

        CliRunResult result = host.Run("generate", "--bogus");

        ExitCodeAssertions.Fail(result);
        result.Output.ShouldContain("--bogus");
    }
}
