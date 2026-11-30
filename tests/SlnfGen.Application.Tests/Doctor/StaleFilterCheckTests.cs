using SlnfGen.Application.Doctor;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Results;
using Xunit;

namespace SlnfGen.Application.Tests.Doctor;

public sealed class StaleFilterCheckTests
{
    private readonly DoctorTestBench bench = new();

    [Fact]
    public void Run_FileListsRemovedProject_ReportsWarningNamingIt()
    {
        bench.AddAppSolution();
        bench.Ports.Files.Store(
            GenerateScenario.DefaultOutput,
            GenerateScenario.Filter(
                TestConfig.DefaultSolutionPath,
                GenerateScenario.AppPath,
                GenerateScenario.OldPath));

        IReadOnlyList<Finding> findings = new StaleFilterCheck().Run(bench.LoadAppContext());

        findings.ShouldBeFinding("DOC043", Severity.Warning, GenerateScenario.DefaultOutput, GenerateScenario.OldPath);
    }

    [Fact]
    public void Run_FileListsOnlyCurrentProjects_ReportsInfo()
    {
        bench.AddAppSolution();
        bench.Ports.Files.Store(GenerateScenario.DefaultOutput, GenerateScenario.AppAndLibFilter());

        IReadOnlyList<Finding> findings = new StaleFilterCheck().Run(bench.LoadAppContext());

        findings.ShouldBeFinding("DOC043", Severity.Info, "lists only projects of its solution");
    }

    [Fact]
    public void Run_FileMissing_ReportsInfoRatherThanAProblem()
    {
        bench.AddAppSolution();

        IReadOnlyList<Finding> findings = new StaleFilterCheck().Run(bench.LoadAppContext());

        findings.ShouldBeFinding("DOC043", Severity.Info, GenerateScenario.DefaultOutput, "does not exist yet");
    }

    [Fact]
    public void Run_FileUnreadable_ReportsWarningWithReason()
    {
        bench.AddAppSolution();
        bench.Ports.Files.StoreUnreadable(
            GenerateScenario.DefaultOutput,
            new Error(ErrorCode.Unexpected, "Corrupt JSON."));

        IReadOnlyList<Finding> findings = new StaleFilterCheck().Run(bench.LoadAppContext());

        findings.ShouldBeFinding("DOC043", Severity.Warning, GenerateScenario.DefaultOutput, "Corrupt JSON.");
    }
}
