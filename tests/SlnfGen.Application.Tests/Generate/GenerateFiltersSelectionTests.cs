using NSubstitute;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;
using Xunit;

namespace SlnfGen.Application.Tests.Generate;

public sealed class GenerateFiltersSelectionTests
{
    private readonly GenerateTestBench bench = new();

    [Fact]
    public void Execute_Filter_IsSelectedAgainstGraphOfItsSolution()
    {
        GenerateScenario.UseAppFilter(bench, withDependencies: false);
        ISelectionResolver selection = SelectionSubstitutes.SelectingNothing();

        bench.CreateUseCase(selection).Execute(TestConfig.Request(), CancellationToken.None);

        selection.Received(1).Resolve(Arg.Is<FilterSpec>(filter => filter.Name == "App"), Arg.Any<ProjectGraph>());
    }
}
