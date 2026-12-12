using SlnfGen.Application.Solutions;
using SlnfGen.Contracts.Projects;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Projects;
using SlnfGen.Infrastructure.Solutions;

namespace SlnfGen.Benchmarks.Support;

/// <summary>
/// Reads a fixture solution the way a run does, and keeps the result for the benchmarks that start from it.
/// </summary>
internal static class SolutionLoader
{
    /// <summary>
    /// Reads a fixture's solution, every project file in it, and the graph that the reads form.
    /// </summary>
    /// <param name="name">The fixture name, such as sdk.</param>
    /// <returns>The snapshot.</returns>
    public static LoadedSolution Load(string name)
    {
        FixtureSolution fixture = FixtureFiles.Get(name);
        Result<SolutionModel> read = new SolutionReader().Read(fixture.SolutionPath);
        if (!read.TryGetValue(out SolutionModel? model))
        {
            throw new InvalidDataException($"{name} solution could not be read.");
        }

        var solutionDirectory = ProjectPath.From(model.Directory);
        IReadOnlyDictionary<string, string> properties =
            PropertyValueResolver.ResolveAll(solutionDirectory, fixture.Properties);
        IProjectReferenceReader reader = new ProjectReferenceReaderFactory().Create(followImports: false, collectEvidence: false);
        List<Result<ProjectReferences>> reads = [];
        foreach (ProjectPath project in model.Projects)
        {
            var request = new ProjectReadRequest(
                SolutionDirectory: model.Directory,
                Project: project,
                Properties: properties);
            reads.Add(reader.Read(request));
        }

        var findings = new List<Finding>();
        Result<ProjectGraph> graph = new SolutionGraphAssembler(model.Projects, reads, findings, collectEvidence: false).Build();
        if (!graph.TryGetValue(out ProjectGraph? builtGraph))
        {
            throw new InvalidDataException($"{name} graph could not be built.");
        }

        return new LoadedSolution(fixture, model, properties, reads, builtGraph);
    }
}
