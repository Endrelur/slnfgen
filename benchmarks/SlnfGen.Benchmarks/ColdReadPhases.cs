using SlnfGen.Application.Solutions;
using SlnfGen.Benchmarks.Support;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Projects;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Configuration;
using SlnfGen.Infrastructure.Projects;
using SlnfGen.Infrastructure.Solutions;

namespace SlnfGen.Benchmarks;

/// <summary>
/// The cold phases of a run up to the graph: load the configuration, read the solution, read every project file, and
/// build the graph. It keeps the results that the selection phases need.
/// </summary>
internal sealed class ColdReadPhases
{
    private ColdReadPhases(SlnfGenConfig config, string configPath, ProjectGraph graph)
    {
        Config = config;
        ConfigPath = configPath;
        Graph = graph;
    }

    /// <summary>
    /// Gets the loaded configuration.
    /// </summary>
    public SlnfGenConfig Config
    {
        get;
    }

    /// <summary>
    /// Gets the path of the configuration file the run loaded.
    /// </summary>
    public string ConfigPath
    {
        get;
    }

    /// <summary>
    /// Gets the graph of the solution.
    /// </summary>
    public ProjectGraph Graph
    {
        get;
    }

    /// <summary>
    /// Runs the four cold phases and prints each one.
    /// </summary>
    /// <param name="fixture">The fixture to read.</param>
    /// <param name="configPath">The configuration file that the run loads.</param>
    /// <param name="clock">Prints the phase timings.</param>
    /// <returns>The results the later phases need.</returns>
    public static ColdReadPhases Run(FixtureSolution fixture, string configPath, PhaseClock clock)
    {
        Result<SlnfGenConfig> loaded = new JsonConfigLoader().Load(configPath);
        loaded.TryGetValue(out SlnfGenConfig? config);
        clock.Mark("load config");

        Result<SolutionModel> solution = new SolutionReader().Read(fixture.SolutionPath);
        solution.TryGetValue(out SolutionModel? model);
        clock.Mark("read solution");

        var solutionDirectory = ProjectPath.From(model!.Directory);
        IReadOnlyDictionary<string, string> properties = PropertyValueResolver.ResolveAll(solutionDirectory, config!.Properties);
        IProjectReferenceReader reader = new ProjectReferenceReaderFactory().Create(followImports: false, collectEvidence: false);
        var reads = new List<Result<ProjectReferences>>();
        foreach (ProjectPath project in model.Projects)
        {
            reads.Add(reader.Read(new ProjectReadRequest(model.Directory, project, properties)));
        }

        clock.Mark("read projects");

        var findings = new List<Finding>();
        Result<ProjectGraph> built = new SolutionGraphAssembler(model.Projects, reads, findings, collectEvidence: false).Build();
        built.TryGetValue(out ProjectGraph? graph);
        clock.Mark("build graph");
        return new ColdReadPhases(config, configPath, graph!);
    }
}
