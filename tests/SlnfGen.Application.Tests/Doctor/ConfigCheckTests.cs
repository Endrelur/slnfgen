using SlnfGen.Application.Doctor;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Results;
using Xunit;

namespace SlnfGen.Application.Tests.Doctor;

public sealed class ConfigCheckTests
{
    private readonly DoctorTestBench bench = new();

    [Fact]
    public void Run_ConfigLoads_ReportsInfoWithFilterCount()
    {
        DoctorContext context = bench.LoadAppContext();

        new ConfigCheck().Run(context).ShouldBeFinding("DOC010", Severity.Info, TestConfig.ConfigPath, "1 filter");
    }

    [Fact]
    public void Run_ConfigInvalid_ReportsErrorWithLoaderMessageAndHint()
    {
        bench.FailConfig(ErrorCode.ConfigInvalid, "Property 'solution' is required.");
        DoctorContext context = bench.LoadConfiguredContext();

        IReadOnlyList<Finding> findings = new ConfigCheck().Run(context);

        findings.ShouldBeFinding("DOC010", Severity.Error, "Property 'solution' is required.");
        findings.Single().ShouldHaveHintContaining("slnfgen schema");
    }

    [Fact]
    public void Run_ConfigNotFound_HintsToCreateOne()
    {
        bench.FailConfig(ErrorCode.ConfigNotFound, "No configuration file.");
        DoctorContext context = bench.LoadConfiguredContext();

        new ConfigCheck().Run(context).Single().ShouldHaveHintContaining("slnfgen init");
    }
}
