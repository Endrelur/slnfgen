using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Init;
using SlnfGen.Domain.Results;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Init;

public sealed class InitConfigUseCaseTests
{
    private const string ConfigFullPath = "/repo/slnfgen.json";
    private const string SolutionFullPath = "/repo/src/App.slnx";

    private readonly InitTestBench bench = new();

    [Fact]
    public void Execute_ConfigAlreadyExists_FailsAndWritesNothing()
    {
        bench.AddConfigFile(ConfigFullPath);
        bench.AddSolutionFile(SolutionFullPath);

        Result<InitResult> result = bench.Execute(InitTestBench.Request(solutionPath: "src/App.slnx"));

        ResultAssertions.ErrorOf(result).Code.ShouldBe(ErrorCode.InvalidArgument);
        ResultAssertions.ErrorOf(result).Message.ShouldContain("already exists");
        bench.Writes.ShouldBeEmpty();
    }

    [Fact]
    public void Execute_ExplicitSolutionMissing_FailsWithSolutionNotFoundAndWritesNothing()
    {
        Result<InitResult> result = bench.Execute(InitTestBench.Request(solutionPath: "src/App.slnx"));

        ResultAssertions.ErrorOf(result).Code.ShouldBe(ErrorCode.SolutionNotFound);
        bench.Writes.ShouldBeEmpty();
    }

    [Fact]
    public void Execute_NoSolutionInWorkingDirectory_FailsAndAsksForSolutionOption()
    {
        bench.SolutionFilesIn(InitTestBench.WorkingDirectory);

        Result<InitResult> result = bench.Execute(InitTestBench.Request());

        ResultAssertions.ErrorOf(result).Code.ShouldBe(ErrorCode.SolutionNotFound);
        ResultAssertions.ErrorOf(result).Message.ShouldContain("--solution");
        bench.Writes.ShouldBeEmpty();
    }

    [Fact]
    public void Execute_TwoSolutionsInWorkingDirectory_FailsListingThemAndAskingForSolutionOption()
    {
        bench.SolutionFilesIn(InitTestBench.WorkingDirectory, "/repo/A.slnx", "/repo/B.sln");

        Result<InitResult> result = bench.Execute(InitTestBench.Request());

        Error error = ResultAssertions.ErrorOf(result);
        error.Code.ShouldBe(ErrorCode.InvalidArgument);
        error.Message.ShouldContain("'/repo/A.slnx'");
        error.Message.ShouldContain("'/repo/B.sln'");
        error.Message.ShouldContain("--solution");
        bench.Writes.ShouldBeEmpty();
    }

    [Fact]
    public void Execute_SingleSolutionInWorkingDirectory_WritesConfigPointingAtIt()
    {
        bench.SolutionFilesIn(InitTestBench.WorkingDirectory, SolutionFullPath);

        InitResult created = ResultAssertions.ValueOf(bench.Execute(InitTestBench.Request()));

        created.SolutionPath.ShouldBe(SolutionFullPath);
        bench.Writes.Single().Config.Solution.ShouldBe("src/App.slnx");
    }

    [Fact]
    public void Execute_ExplicitSolutionExists_WritesStarterConfigAndReturnsBothPaths()
    {
        bench.AddSolutionFile(SolutionFullPath);

        Result<InitResult> result = bench.Execute(InitTestBench.Request(solutionPath: "src/App.slnx"));
        InitResult created = ResultAssertions.ValueOf(result);

        created.ConfigPath.ShouldBe(ConfigFullPath);
        created.SolutionPath.ShouldBe(SolutionFullPath);
        bench.Writes.Single().Path.ShouldBe(ConfigFullPath);
    }

    [Fact]
    public void Execute_WriterFails_ReturnsTheWriterFailure()
    {
        bench.AddSolutionFile(SolutionFullPath);
        var writeError = new Error(ErrorCode.OutputWriteFailed, "Disk full.", ConfigFullPath);
        bench.FailWrite(writeError);

        Result<InitResult> result = bench.Execute(InitTestBench.Request(solutionPath: "src/App.slnx"));

        ResultAssertions.ErrorOf(result).ShouldBe(writeError);
    }
}
