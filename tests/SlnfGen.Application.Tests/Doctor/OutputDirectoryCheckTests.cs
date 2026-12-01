using NSubstitute;
using SlnfGen.Application.Doctor;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;
using Xunit;

namespace SlnfGen.Application.Tests.Doctor;

public sealed class OutputDirectoryCheckTests
{
    private const string FiltersDirectory = "/repo/config/filters";

    private readonly DoctorTestBench bench = new();

    [Fact]
    public void Run_WritableDirectory_ReportsInfoOncePerDirectory()
    {
        bench.AddAppSolution();
        FilterSpec app = DoctorTestBench.AppFilter();
        FilterSpec lib = FilterSpecBuilder.Named("Lib").Include("Lib").Build();

        DoctorContext context = bench.LoadContext(app, lib);
        IReadOnlyList<Finding> findings = new OutputDirectoryCheck(bench.FileSystem).Run(context);

        findings.ShouldBeFinding("DOC042", Severity.Info, TestConfig.ConfigDirectory);
    }

    [Fact]
    public void Run_DirectoryNotWritable_ReportsErrorNamingDirectory()
    {
        bench.AddAppSolution();
        bench.FileSystem.CanWriteToDirectory(TestConfig.ConfigDirectory).Returns(returnThis: false);

        IReadOnlyList<Finding> findings = new OutputDirectoryCheck(bench.FileSystem).Run(bench.LoadAppContext());

        findings.ShouldBeFinding("DOC042", Severity.Error, TestConfig.ConfigDirectory);
    }

    [Fact]
    public void Run_DirectoryMissing_JudgesItsNearestExistingParent()
    {
        bench.AddAppSolution();
        bench.FileSystem.DirectoryExists(FiltersDirectory).Returns(returnThis: false);
        bench.FileSystem.CanWriteToDirectory(TestConfig.ConfigDirectory).Returns(returnThis: false);
        FilterSpec filter = FilterSpecBuilder.Named("App").Include("App").WritingTo(directory: "filters").Build();

        DoctorContext context = bench.LoadContext(filter);
        IReadOnlyList<Finding> findings = new OutputDirectoryCheck(bench.FileSystem).Run(context);

        findings.ShouldBeFinding("DOC042", Severity.Error, FiltersDirectory);
    }

    [Fact]
    public void Run_PathBelowARegularFile_ReportsErrorNamingDirectoryEvenWhenAncestorIsWritable()
    {
        bench.AddAppSolution();
        bench.FileSystem.DirectoryExists(FiltersDirectory).Returns(returnThis: false);
        bench.FileSystem.FileExists(FiltersDirectory).Returns(returnThis: true);
        bench.FileSystem.CanWriteToDirectory(TestConfig.ConfigDirectory).Returns(returnThis: true);
        FilterSpec filter = FilterSpecBuilder.Named("App").Include("App").WritingTo(directory: "filters").Build();

        DoctorContext context = bench.LoadContext(filter);
        IReadOnlyList<Finding> findings = new OutputDirectoryCheck(bench.FileSystem).Run(context);

        findings.ShouldBeFinding("DOC042", Severity.Error, FiltersDirectory);
    }
}
