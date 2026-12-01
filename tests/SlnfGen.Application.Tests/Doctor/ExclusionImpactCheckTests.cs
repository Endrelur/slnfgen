using SlnfGen.Application.Doctor;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;
using Xunit;

namespace SlnfGen.Application.Tests.Doctor;

public sealed class ExclusionImpactCheckTests
{
    private readonly DoctorTestBench bench = new();

    [Fact]
    public void Run_ExclusionBreaksReference_ReportsWarningNamingBothProjects()
    {
        bench.AddAppSolution();
        FilterSpec filter =
            FilterSpecBuilder.Named("App").Include("App", withDependencies: true).Exclude("Lib").Build();

        IReadOnlyList<Finding> findings = new ExclusionImpactCheck().Run(bench.LoadContext(filter));

        findings.ShouldBeFinding("SEL002", Severity.Warning, GenerateScenario.AppPath, GenerateScenario.LibPath);
    }

    [Fact]
    public void Run_ExclusionBreaksNothing_ReportsInfo()
    {
        bench.AddAppSolution();

        IReadOnlyList<Finding> findings = new ExclusionImpactCheck().Run(bench.LoadAppContext());

        findings.ShouldBeFinding("DOC041", Severity.Info, "'App'");
    }
}
