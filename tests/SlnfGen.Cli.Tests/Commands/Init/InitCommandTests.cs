using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.Contracts.Init;
using SlnfGen.Domain.Results;

using Xunit;

namespace SlnfGen.Cli.Tests.Commands.Init;

/// <summary>
/// Checks that init builds its request from the options and the working directory, and maps its failures to exit codes.
/// </summary>
public sealed class InitCommandTests
{
    [Fact]
    public void Init_WithoutOptions_CreatesSlnfgenJsonInTheWorkingDirectory()
    {
        var host = CliTestHost.WithSubstitutes();

        host.Run("init");

        InitRequest request = host.UseCases.Init.ReceivedRequest();
        request.ConfigPath.ShouldBe(Path.Combine(host.Environment.WorkingDirectory, "slnfgen.json"));
        request.SolutionPath.ShouldBeNull();
        request.WorkingDirectory.ShouldBe(host.Environment.WorkingDirectory);
    }

    [Fact]
    public void Init_WithNameSolutionAndOutput_BuildsThePathsFromThem()
    {
        var host = CliTestHost.WithSubstitutes();

        host.Run("init", "my.json", "--solution", "App.slnx", "--output", "configs");

        InitRequest request = host.UseCases.Init.ReceivedRequest();
        request.ConfigPath.ShouldBe(Path.Combine("configs", "my.json"));
        request.SolutionPath.ShouldBe("App.slnx");
    }

    [Fact]
    public void Init_WithShortOptions_ReadsTheSameValues()
    {
        var host = CliTestHost.WithSubstitutes();

        host.Run("init", "-s", "App.slnx", "-o", "configs");

        host.UseCases.Init.ReceivedRequest().SolutionPath.ShouldBe("App.slnx");
        host.UseCases.Init.ReceivedRequest().ConfigPath.ShouldBe(Path.Combine("configs", "slnfgen.json"));
    }

    [Fact]
    public void Init_OnSuccess_NamesTheConfigFileThatWasCreated()
    {
        var host = CliTestHost.WithSubstitutes();

        CliRunResult result = host.Run("init");

        result.ExitCode.ShouldBe(0);
        result.Output.ShouldContain("slnfgen.json");
    }

    [Theory]
    [InlineData(ErrorCode.InvalidArgument, 2)]
    [InlineData(ErrorCode.SolutionNotFound, 4)]
    [InlineData(ErrorCode.OutputWriteFailed, 5)]
    [InlineData(ErrorCode.Unexpected, 70)]
    public void Init_ExitsWithTheCodeOfItsFailure(ErrorCode code, int expectedExitCode)
    {
        var host = CliTestHost.WithSubstitutes();
        host.UseCases.Init.Returns(Result.Failure<InitResult>(new Error(code, "The cause of the failure.", Path: null)));

        CliRunResult result = host.Run("init");

        result.ExitCode.ShouldBe(expectedExitCode);
        result.Output.ShouldContain("The cause of the failure.");
    }
}
