using NSubstitute;
using SlnfGen.Application.Doctor;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Environment;
using SlnfGen.Contracts.FileSystem;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Builds doctor values by hand, for the cases that the real loading cannot produce, such as a failed selection. Creates
/// the check substitutes that report fixed findings, so that tests of the use case control what each check reports, and
/// lists the registered checks for the scenario tests.
/// </summary>
internal static class DoctorFixtures
{
    /// <summary>
    /// Creates a check that reports the given findings whatever the context holds.
    /// </summary>
    /// <param name="findings">The findings the check reports.</param>
    /// <returns>The check substitute.</returns>
    public static IDoctorCheck Reporting(params Finding[] findings)
    {
        IDoctorCheck check = Substitute.For<IDoctorCheck>();
        check.Run(Arg.Any<DoctorContext>()).Returns(findings);
        return check;
    }

    /// <summary>
    /// Asserts that a check was never run.
    /// </summary>
    /// <param name="check">The check substitute.</param>
    public static void ShouldNotHaveRun(IDoctorCheck check)
    {
        check.DidNotReceive().Run(Arg.Any<DoctorContext>());
    }

    /// <summary>
    /// Creates a context that holds the given solutions and a configuration that loads.
    /// </summary>
    /// <param name="solutions">The solutions the context holds.</param>
    /// <returns>The context.</returns>
    public static DoctorContext ContextWith(params DoctorSolution[] solutions)
    {
        return new DoctorContext(
            ConfigPath: TestConfig.ConfigPath,
            Config: Result.Success(TestConfig.With()),
            Solutions: solutions);
    }

    /// <summary>
    /// Creates every doctor check, in the order that the composition root registers them, wired to the given probes.
    /// </summary>
    /// <param name="environment">The environment probe the environment check reads.</param>
    /// <param name="fileSystem">The file system probe the file checks read.</param>
    /// <returns>The checks.</returns>
    public static IEnumerable<IDoctorCheck> StandardChecks(IEnvironmentProbe environment, IFileSystemProbe fileSystem)
    {
        return
        [
            new EnvironmentCheck(environment),
            new ConfigCheck(),
            new SolutionCheck(),
            new ProjectFilesExistCheck(fileSystem),
            new GraphCheck(),
            new FilterPatternsCheck(),
            new ExclusionImpactCheck(),
            new OutputDirectoryCheck(fileSystem),
            new StaleFilterCheck(),
        ];
    }

    /// <summary>
    /// Creates a solution that holds one filter and has no graph, so that a test can give the filter any selection.
    /// </summary>
    /// <param name="filter">The filter the solution holds.</param>
    /// <returns>The solution.</returns>
    public static DoctorSolution SolutionHolding(DoctorFilter filter)
    {
        var model = new SolutionModel(GenerateScenario.SolutionPath, "/repo/src", [], []);
        return new DoctorSolution(
            SolutionPath: GenerateScenario.SolutionPath,
            Model: Result.Success(model),
            Graph: null,
            LoadFindings: [],
            Filters: [filter]);
    }

    /// <summary>
    /// Creates the App filter whose selection failed with the given message.
    /// </summary>
    /// <param name="message">The message of the selection failure.</param>
    /// <returns>The filter.</returns>
    public static DoctorFilter FilterWithFailedSelection(string message)
    {
        var error = new Error(ErrorCode.InvalidArgument, message);
        return new DoctorFilter(
            Spec: DoctorTestBench.AppFilter(),
            OutputPath: GenerateScenario.DefaultOutput,
            Selection: Result.Failure<SelectionResult>(error),
            ExistingFilter: Result.Failure<SolutionFilter>(new Error(ErrorCode.FilterNotFound, "None.")));
    }
}
