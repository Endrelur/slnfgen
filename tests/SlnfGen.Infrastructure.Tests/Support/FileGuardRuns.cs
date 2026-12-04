using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Projects;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Runs the file-guard operations with a time limit and skips the device and pipe cases where the platform cannot
/// create them, so that the two file guard test classes share one definition of both.
/// </summary>
internal static class FileGuardRuns
{
    /// <summary>
    /// The time an operation may take. A file read that blocks or never reaches the end fails after this time.
    /// </summary>
    private static readonly TimeSpan CompletionTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Runs an operation on a worker thread and waits for it, so that an operation that blocks fails the test.
    /// </summary>
    /// <typeparam name="T">The type of the result.</typeparam>
    /// <param name="operation">The file operation to run.</param>
    /// <returns>The result of the operation.</returns>
    public static T Completing<T>(Func<T> operation)
    {
        Task<T> task = Task.Run(operation);
        task.Wait(CompletionTimeout).ShouldBeTrue(
            $"The operation did not finish within {CompletionTimeout.TotalSeconds} seconds: it blocked or read without end.");
        return task.Result;
    }

    /// <summary>
    /// Skips the test with a reason when the device, pipe and symbolic link cases cannot run here, because they use Linux file kinds.
    /// On Linux it does nothing and the test runs.
    /// </summary>
    public static void SkipUnlessLinux()
    {
        if (!OperatingSystem.IsLinux())
        {
            Assert.Skip("Device, named pipe and symbolic link cases use Linux file kinds (statx) and are skipped on Windows.");
        }
    }

    /// <summary>
    /// Reads one project file the way generate does: the project is named relative to the solution folder.
    /// </summary>
    /// <param name="solutionDirectory">The folder that holds the project.</param>
    /// <param name="projectName">The project file, relative to the folder.</param>
    /// <returns>The references of the project, or the failure of the reader.</returns>
    public static Result<ProjectReferences> ReadProject(string solutionDirectory, string projectName)
    {
        ProjectReadRequest request = new(
            SolutionDirectory: solutionDirectory,
            Project: ProjectPath.From(projectName),
            Properties: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
        return new ProjectReferenceReaderFactory().Create(followImports: false, collectEvidence: false).Read(request);
    }
}
