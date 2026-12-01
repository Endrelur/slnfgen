using Shouldly;
using SlnfGen.Application.Solutions;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Filters;
using Xunit;

namespace SlnfGen.Application.Tests.Solutions;

public sealed class ConfigPathResolverTests
{
    [Fact]
    public void SolutionPathOf_FilterWithoutOwnSolution_UsesConfigSolutionRelativeToConfigDirectory()
    {
        ConfigPathResolver paths = Resolver(defaultSolution: "../src/App.slnx");
        FilterSpec filter = FilterSpecBuilder.Named("App").Build();

        paths.SolutionPathOf(filter).Value.ShouldBe("/repo/src/App.slnx");
    }

    [Fact]
    public void SolutionPathOf_FilterWithOwnSolution_UsesFilterSolutionInstead()
    {
        ConfigPathResolver paths = Resolver(defaultSolution: "../src/App.slnx");
        FilterSpec filter = FilterSpecBuilder.Named("Api").ForSolution("../services/Api.slnx").Build();

        paths.SolutionPathOf(filter).Value.ShouldBe("/repo/services/Api.slnx");
    }

    [Fact]
    public void OutputPathOf_NoOutputSettings_WritesNamedFileInConfigDirectory()
    {
        ConfigPathResolver paths = Resolver(defaultSolution: "../src/App.slnx");
        FilterSpec filter = FilterSpecBuilder.Named("Backend").Build();

        paths.OutputPathOf(filter).Value.ShouldBe("/repo/config/Backend.slnf");
    }

    [Fact]
    public void OutputPathOf_DirectoryAndFileName_UsesBothRelativeToConfigDirectory()
    {
        ConfigPathResolver paths = Resolver(defaultSolution: "../src/App.slnx");
        FilterSpec filter = FilterSpecBuilder.Named("Backend")
            .WritingTo(directory: "filters", fileName: "api.slnf")
            .Build();

        paths.OutputPathOf(filter).Value.ShouldBe("/repo/config/filters/api.slnf");
    }

    [Fact]
    public void OutputPathOf_DirectoryOnly_KeepsFileNameDerivedFromFilterName()
    {
        ConfigPathResolver paths = Resolver(defaultSolution: "../src/App.slnx");
        FilterSpec filter = FilterSpecBuilder.Named("Backend").WritingTo(directory: "filters").Build();

        paths.OutputPathOf(filter).Value.ShouldBe("/repo/config/filters/Backend.slnf");
    }

    [Fact]
    public void SolutionPathInFilter_OutputInConfigDirectory_ClimbsOutOfConfigDirectoryToSolution()
    {
        ConfigPathResolver paths = Resolver(defaultSolution: "../src/App.slnx");
        FilterSpec filter = FilterSpecBuilder.Named("App").Build();

        paths.SolutionPathInFilter(filter).ShouldBe("../src/App.slnx");
    }

    [Fact]
    public void SolutionPathInFilter_OutputInSubfolder_ClimbsFromSubfolderToSolution()
    {
        ConfigPathResolver paths = Resolver(defaultSolution: "../src/App.slnx");
        FilterSpec filter = FilterSpecBuilder.Named("App").WritingTo(directory: "filters").Build();

        paths.SolutionPathInFilter(filter).ShouldBe("../../src/App.slnx");
    }

    [Fact]
    public void SolutionPathInFilter_SolutionNextToOutput_IsFileNameOnly()
    {
        ConfigPathResolver paths = Resolver(defaultSolution: "App.slnx");
        FilterSpec filter = FilterSpecBuilder.Named("App").Build();

        paths.SolutionPathInFilter(filter).ShouldBe("App.slnx");
    }

    [Fact]
    public void SolutionPathInFilter_FilterWithOwnSolutionInOtherFolder_IsRelativeToOutputFolder()
    {
        ConfigPathResolver paths = Resolver(defaultSolution: "../src/App.slnx");
        FilterSpec filter = FilterSpecBuilder.Named("Api").ForSolution("../services/Api.slnx").Build();

        paths.SolutionPathInFilter(filter).ShouldBe("../services/Api.slnx");
    }

    private static ConfigPathResolver Resolver(string defaultSolution)
    {
        SlnfGenConfig config = new(
            ConfigDirectory: "/repo/config",
            Solution: defaultSolution,
            Properties: new Dictionary<string, string>(StringComparer.Ordinal),
            Filters: []);
        return new ConfigPathResolver(config);
    }

    [Fact]
    public void ResolvedProperties_ReadTwice_ReturnsTheSameValuesWithoutResolvingAgain()
    {
        var resolver = new ConfigPathResolver(TestConfig.With());

        resolver.ResolvedProperties.ShouldBeSameAs(resolver.ResolvedProperties);
    }
}
