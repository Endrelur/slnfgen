using NSubstitute;
using Shouldly;
using SlnfGen.Application.Doctor;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Results;
using Xunit;

namespace SlnfGen.Application.Tests.Doctor;

public sealed class ProjectFilesExistCheckTests
{
    private const string LibFullPath = "/repo/src/Lib/Lib.csproj";

    private readonly DoctorTestBench bench = new();

    [Fact]
    public void Run_AllProjectsExist_ReportsInfoWithProjectCount()
    {
        bench.AddAppSolution();
        IReadOnlyList<Finding> findings =
            new ProjectFilesExistCheck(bench.Probes.FileSystem).Run(bench.LoadAppContext());

        findings.ShouldBeFinding("DOC021", Severity.Info, GenerateScenario.SolutionPath, "2 project(s)");
    }

    [Fact]
    public void Run_ProjectMissing_ReportsErrorNamingProjectAndItsPath()
    {
        bench.AddAppSolution();
        bench.Probes.FileSystem.FileExists(LibFullPath).Returns(returnThis: false);
        IReadOnlyList<Finding> findings =
            new ProjectFilesExistCheck(bench.Probes.FileSystem).Run(bench.LoadAppContext());

        findings.ShouldBeFinding("DOC021", Severity.Error, GenerateScenario.LibPath, LibFullPath);
    }

    [Fact]
    public void Run_SolutionUnreadable_ReportsNothing()
    {
        bench.Ports.Solutions.Fail(GenerateScenario.SolutionPath, new Error(ErrorCode.SolutionNotFound, "Missing."));
        IReadOnlyList<Finding> findings =
            new ProjectFilesExistCheck(bench.Probes.FileSystem).Run(bench.LoadAppContext());

        findings.ShouldBeEmpty();
    }
}
