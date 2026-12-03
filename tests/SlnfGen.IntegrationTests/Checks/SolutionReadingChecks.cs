using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.SolutionPersistence.Serializer;
using Shouldly;
using SlnfGen.Cli.Composition;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using SlnfGen.IntegrationTests.Support;
using Xunit;
using LibrarySolution = Microsoft.VisualStudio.SolutionPersistence.Model.SolutionModel;

namespace SlnfGen.IntegrationTests.Checks;

/// <summary>
/// Compares the project list that slnfgen reads from a pinned <c>.slnx</c> fixture with the list that the Microsoft solution
/// library reads from the same file.
/// </summary>
internal static class SolutionReadingChecks
{
    /// <summary>
    /// Checks that the solution reader lists the same projects, in the same order, as the library, and that the count is the
    /// one the oracle recorded for the pinned commit.
    /// </summary>
    /// <param name="fixtureName">The fixture to read, such as sdk.</param>
    public static void ListsTheSameProjectsInTheSameOrderAsTheLibrary(string fixtureName)
    {
        using var scenario = RepositoryScenario.Open(fixtureName);

        SolutionModel model = ReadWithProgram(scenario.SolutionPath);
        IReadOnlyList<string> library = LibraryProjectList(scenario.SolutionPath);

        model.Projects.Select(project => project.Value).ShouldBe(library);
        model.Projects.Count.ShouldBe(scenario.Pin.RequireExpectations().Oracle.ProjectsInSolution);
    }

    // The reader is taken from the same composition the program uses, so the check reads through the public contract.
    private static SolutionModel ReadWithProgram(string solutionPath)
    {
        ISolutionReader reader = new ServiceCollection()
            .AddSlnfGen()
            .BuildServiceProvider()
            .GetRequiredService<ISolutionReader>();
        Result<SolutionModel> result = reader.Read(solutionPath);
        if (result.TryGetError(out Error error))
        {
            Assert.Fail(error.Message);
        }

        result.TryGetValue(out SolutionModel? model);
        return model!;
    }

    // The rule is written out here, not called from the product, so that the oracle does not run the code under test. It
    // is the same rule: relative to the solution folder, sorted ignoring case, without duplicates.
    private static List<string> LibraryProjectList(string solutionPath)
    {
        var directory = ProjectPath.From(Path.GetDirectoryName(solutionPath)!);
        return LibraryPaths(solutionPath)
            .Select(path => ProjectPath.Relative(directory, directory.Combine(path)))
            .Distinct()
            .OrderBy(path => path.Value, StringComparer.OrdinalIgnoreCase)
            .Select(path => path.Value)
            .ToList();
    }

    private static List<string> LibraryPaths(string solutionPath)
    {
        using FileStream stream = File.OpenRead(solutionPath);
        return ReadLibrary(stream);
    }

    // The library reads the stream asynchronously, so the wait is here, where the stream is still open.
    private static List<string> ReadLibrary(Stream stream)
    {
        LibrarySolution library = SolutionSerializers.SlnXml.OpenAsync(stream, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        return library.SolutionProjects.Select(project => project.FilePath).ToList();
    }
}
