using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Domain.Filters;
using Xunit;

namespace SlnfGen.Application.Tests.Init;

public sealed class InitStarterConfigTests
{
    private const string SolutionFullPath = "/repo/src/App.slnx";

    private readonly InitTestBench bench = new();

    [Fact]
    public void Execute_ConfigInSubfolder_StoresSolutionRelativeToConfigFolderWithForwardSlashes()
    {
        bench.AddSolutionFile(SolutionFullPath);

        bench.Execute(InitTestBench.Request(configPath: "config/slnfgen.json", solutionPath: "src/App.slnx"));

        bench.Writes.Single().Config.Solution.ShouldBe("../src/App.slnx");
        bench.Writes.Single().Config.ConfigDirectory.ShouldBe("/repo/config");
    }

    [Fact]
    public void Execute_Written_RequestsSchemaReference()
    {
        bench.AddSolutionFile(SolutionFullPath);

        bench.Execute(InitTestBench.Request(solutionPath: "src/App.slnx"));

        bench.Writes.Single().IncludeSchemaReference.ShouldBeTrue();
    }

    [Fact]
    public void Execute_Written_HoldsOneDefaultFilterThatExcludesTests()
    {
        bench.AddSolutionFile(SolutionFullPath);

        bench.Execute(InitTestBench.Request(solutionPath: "src/App.slnx"));

        FilterSpec filter = bench.Writes.Single().Config.Filters.Single();
        filter.Name.ShouldBe("default");
        filter.Solution.ShouldBeNull();
        filter.Output.Directory.ShouldBeNull();
        filter.Output.FileName.ShouldBeNull();
        filter.Include.ShouldBeEmpty();
        filter.Exclude.Single().Pattern.ShouldBe("**/*Tests*");
        filter.Exclude.Single().WithDependencies.ShouldBeFalse();
    }
}
