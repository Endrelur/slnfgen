using NSubstitute;
using SlnfGen.Application.Doctor;
using SlnfGen.Application.Selection;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Environment;
using SlnfGen.Contracts.FileSystem;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Results;
using SlnfGen.TestSupport;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Wires the doctor's ports to substitutes that answer from registered solutions and filter files, and runs the doctor
/// use case over them. The selection is the real implementation, so tests describe doctor behaviour and not the plumbing.
/// A healthy machine is the default: the SDK is present, the terminal is interactive, and every path exists and is writable.
/// </summary>
internal sealed class DoctorTestBench
{
    /// <summary>
    /// Creates the substitutes with the defaults of a healthy machine.
    /// </summary>
    public DoctorTestBench()
    {
        Environment.RuntimeDescription.Returns(".NET 10.0.0 runtime");
        Environment.IsDotnetSdkAvailable().Returns(returnThis: true);
        Environment.IsInteractiveTerminal.Returns(returnThis: true);
        FileSystem.FileExists(Arg.Any<string>()).Returns(returnThis: true);
        FileSystem.DirectoryExists(Arg.Any<string>()).Returns(returnThis: true);
        FileSystem.CanWriteToDirectory(Arg.Any<string>()).Returns(returnThis: true);
    }

    /// <summary>
    /// Gets the environment probe substitute, which describes a healthy machine unless a test changes it.
    /// </summary>
    public IEnvironmentProbe Environment { get; } = Substitute.For<IEnvironmentProbe>();

    /// <summary>
    /// Gets the file system probe substitute, which describes a healthy machine unless a test changes it.
    /// </summary>
    public IFileSystemProbe FileSystem { get; } = Substitute.For<IFileSystemProbe>();

    /// <summary>
    /// Gets the substitutes for the configuration, solution, project and filter ports, shared with the generate tests.
    /// </summary>
    public GenerateTestBench Ports { get; } = new();

    /// <summary>
    /// Builds the filter that includes the App project, which <see cref="AddAppSolution"/> registers.
    /// </summary>
    /// <returns>The App filter.</returns>
    public static FilterSpec AppFilter()
    {
        return FilterSpecBuilder.Named("App").Include("App").Build();
    }

    /// <summary>
    /// Makes the configuration loader return a configuration with the given filters.
    /// </summary>
    /// <param name="filters">The filters, in configuration order.</param>
    public void UseConfig(params FilterSpec[] filters)
    {
        TestConfig.Use(Ports.ConfigLoader, filters);
    }

    /// <summary>
    /// Makes the configuration loader fail with a configuration error.
    /// </summary>
    /// <param name="code">The category of the failure.</param>
    /// <param name="message">What the loader reports.</param>
    public void FailConfig(ErrorCode code, string message)
    {
        TestConfig.Fail(Ports.ConfigLoader, new Error(Code: code, Message: message, Path: TestConfig.ConfigPath));
    }

    /// <summary>
    /// Registers the App solution, in which the App project references the Lib project.
    /// </summary>
    public void AddAppSolution()
    {
        GenerateScenario.AddAppSolution(Ports);
    }

    /// <summary>
    /// Loads the doctor context for the given filters, as the use case does before it runs the checks.
    /// </summary>
    /// <param name="filters">The filters of the configuration.</param>
    /// <returns>The loaded context.</returns>
    public DoctorContext LoadContext(params FilterSpec[] filters)
    {
        UseConfig(filters);
        return LoadConfiguredContext();
    }

    /// <summary>
    /// Loads the doctor context with whatever the configuration loader is set to answer.
    /// </summary>
    /// <returns>The loaded context.</returns>
    public DoctorContext LoadConfiguredContext()
    {
        return BuildContext(CancellationToken.None);
    }

    /// <summary>
    /// Loads the doctor context for the configured filters after the user has cancelled the run.
    /// </summary>
    /// <returns>The loaded context, which holds no solutions.</returns>
    public DoctorContext LoadContextCancelled()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        return BuildContext(cancellation.Token);
    }

    /// <summary>
    /// Loads the doctor context for the configured filters, with the run cancelled while the first project is read, so
    /// that the solution graph cannot be built.
    /// </summary>
    /// <returns>The loaded context.</returns>
    public DoctorContext LoadContextCancelledDuringRead()
    {
        using var cancellation = new CancellationTokenSource();
        Ports.ProjectReader
            .Read(Arg.Any<ProjectReadRequest>())
            .Returns(_ =>
            {
                cancellation.Cancel();
                return Result.Failure<ProjectReferences>(new Error(ErrorCode.ProjectUnreadable, "Cancelled while reading."));
            });
        return BuildContext(cancellation.Token);
    }

    /// <summary>
    /// Loads the doctor context for the App filter.
    /// </summary>
    /// <returns>The loaded context.</returns>
    public DoctorContext LoadAppContext()
    {
        return LoadContext(AppFilter());
    }

    /// <summary>
    /// Loads the App filter and returns the solution that holds it.
    /// </summary>
    /// <returns>The App solution as loaded.</returns>
    public DoctorSolution LoadAppSolution()
    {
        return LoadAppContext().Solutions.Single();
    }

    /// <summary>
    /// Loads the App filter and returns it as loaded.
    /// </summary>
    /// <returns>The App filter as loaded.</returns>
    public DoctorFilter LoadAppFilter()
    {
        return LoadAppSolution().Filters.Single();
    }

    /// <summary>
    /// Runs every registered check against the configured filters.
    /// </summary>
    /// <returns>The report.</returns>
    public DoctorReport RunStandardChecks()
    {
        return Execute(DoctorFixtures.StandardChecks(Environment, FileSystem));
    }

    /// <summary>
    /// Runs the use case with the given checks and asserts that it succeeded.
    /// </summary>
    /// <param name="checks">The checks to run, in order.</param>
    /// <returns>The report.</returns>
    public DoctorReport Execute(IEnumerable<IDoctorCheck> checks)
    {
        return ResultAssertions.ValueOf(Attempt(checks, CancellationToken.None));
    }

    /// <summary>
    /// Runs the use case with the given checks without asserting the outcome.
    /// </summary>
    /// <param name="checks">The checks to run, in order.</param>
    /// <param name="cancellationToken">The token the run observes.</param>
    /// <returns>The result of the run.</returns>
    public Result<DoctorReport> Attempt(IEnumerable<IDoctorCheck> checks, CancellationToken cancellationToken)
    {
        return CreateUseCase(checks).Execute(new DoctorRequest(TestConfig.ConfigPath), cancellationToken);
    }

    /// <summary>
    /// Creates the doctor use case over this bench's substitutes, with the real selection.
    /// </summary>
    /// <param name="checks">The checks the use case runs, in order.</param>
    /// <returns>The use case.</returns>
    private DoctorUseCase CreateUseCase(IEnumerable<IDoctorCheck> checks)
    {
        return new DoctorUseCase(
            configLoader: Ports.ConfigLoader,
            solutionReader: Ports.SolutionReader,
            projectReferenceReader: Ports.ProjectReader,
            selectionResolver: new SelectionResolver(),
            filterStore: Ports.FilterStore,
            checks: checks);
    }

    /// <summary>
    /// Loads the context with the real context builder, as the use case does before it runs the checks.
    /// </summary>
    /// <param name="cancellationToken">The token the loading observes.</param>
    /// <returns>The loaded context.</returns>
    private DoctorContext BuildContext(CancellationToken cancellationToken)
    {
        var builder = new DoctorContextBuilder(
            configLoader: Ports.ConfigLoader,
            solutionReader: Ports.SolutionReader,
            projectReader: Ports.ProjectReader,
            selectionResolver: new SelectionResolver(),
            filterStore: Ports.FilterStore);
        return builder.Build(TestConfig.ConfigPath, cancellationToken);
    }
}
