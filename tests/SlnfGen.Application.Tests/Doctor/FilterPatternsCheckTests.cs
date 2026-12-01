using SlnfGen.Application.Doctor;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;
using Xunit;

namespace SlnfGen.Application.Tests.Doctor;

public sealed class FilterPatternsCheckTests
{
    private readonly DoctorTestBench bench = new();

    [Fact]
    public void Run_IncludeMatchesNothing_ReportsErrorNamingFilterAndPattern()
    {
        bench.AddAppSolution();
        FilterSpec filter = FilterSpecBuilder.Named("App").Include("Missing").Build();

        IReadOnlyList<Finding> findings = new FilterPatternsCheck().Run(bench.LoadContext(filter));

        findings.ShouldBeFinding("SEL001", Severity.Error, "'App'", "include", "'Missing'");
    }

    [Fact]
    public void Run_ExcludeMatchesNothing_ReportsErrorNamingFilterAndPattern()
    {
        bench.AddAppSolution();
        FilterSpec filter = FilterSpecBuilder.Named("App").Include("App").Exclude("Gone").Build();

        IReadOnlyList<Finding> findings = new FilterPatternsCheck().Run(bench.LoadContext(filter));

        findings.ShouldBeFinding("SEL001", Severity.Error, "'App'", "exclude", "'Gone'");
    }

    [Fact]
    public void Run_EveryPatternMatches_ReportsInfo()
    {
        bench.AddAppSolution();

        IReadOnlyList<Finding> findings = new FilterPatternsCheck().Run(bench.LoadAppContext());

        findings.ShouldBeFinding("DOC040", Severity.Info, "'App'");
    }

    [Fact]
    public void Run_SelectionFailed_ReportsErrorNamingFilter()
    {
        DoctorFilter filter = DoctorFixtures.FilterWithFailedSelection("Cycle bookkeeping failed.");

        DoctorContext context = DoctorFixtures.ContextWith(DoctorFixtures.SolutionHolding(filter));
        IReadOnlyList<Finding> findings = new FilterPatternsCheck().Run(context);

        findings.ShouldBeFinding("DOC040", Severity.Error, "'App'", "Cycle bookkeeping failed.");
    }
}
