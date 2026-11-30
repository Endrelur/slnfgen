using NSubstitute;
using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Doctor;
using Xunit;

namespace SlnfGen.Application.Tests.Doctor;

public sealed class DoctorContextSharingTests
{
    private readonly DoctorTestBench bench = new();

    [Fact]
    public void LoadContext_TwoFiltersUseOneSolution_ReadsItOnce()
    {
        bench.AddAppSolution();

        bench.LoadContext(DoctorTestBench.AppFilter(), FilterSpecBuilder.Named("Lib").Include("Lib").Build());

        bench.Ports.SolutionReader.Received(1).Read(GenerateScenario.SolutionPath);
    }

    [Fact]
    public void LoadContext_TwoSolutions_LoadsEachAndAttachesItsFilters()
    {
        bench.AddAppSolution();
        const string otherSolution = "/repo/other/Other.slnx";
        bench.Ports.Solutions.Add(new SolutionFixture(otherSolution).WithProject("Other/Other.csproj"));

        DoctorContext context = bench.LoadContext(
            DoctorTestBench.AppFilter(),
            FilterSpecBuilder.Named("OtherOnly").ForSolution("../other/Other.slnx").Include("Other").Build());

        context.Solutions.Count.ShouldBe(2);
        context.Solutions[0].SolutionPath.ShouldBe(GenerateScenario.SolutionPath);
        context.Solutions[0].Filters.Single().Spec.Name.ShouldBe("App");
        context.Solutions[1].SolutionPath.ShouldBe(otherSolution);
        context.Solutions[1].Filters.Single().Spec.Name.ShouldBe("OtherOnly");
    }
}
