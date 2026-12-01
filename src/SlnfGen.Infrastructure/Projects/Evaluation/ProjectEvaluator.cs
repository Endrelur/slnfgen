using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Evaluates one project: its own statements and the imports they lead to, then its item groups, and turns the result into the
/// references that the graph uses.
/// </summary>
/// <param name="run">The run that shares the parsed files and the answers about the disk.</param>
/// <param name="solutionDirectory">The folder of the solution, which the references are relative to.</param>
/// <param name="configuredProperties">The properties that the configuration sets, which win over every file.</param>
internal sealed class ProjectEvaluator(
    EvaluationRun run,
    ProjectPath solutionDirectory,
    IReadOnlyDictionary<string, string> configuredProperties)
{
    /// <summary>
    /// Evaluates a parsed project.
    /// </summary>
    /// <param name="document">The project file, parsed.</param>
    /// <param name="fullPath">The full path of the project file.</param>
    /// <param name="project">The project, relative to the solution.</param>
    /// <returns>The references of the project, resolved and unresolved.</returns>
    public ProjectReferences Evaluate(ProjectDocument document, ProjectPath fullPath, ProjectPath project)
    {
        var source = SourceFile.Of(fullPath);
        ProjectState state = new(source, solutionDirectory, run, configuredProperties);
        state.ImportChain.Add(source.FullPath);
        new PropertyPass(state).Walk(document.Body, source, Verdict.True, level: 0);
        new ItemPass(state).Run();
        return Collect(state, project);
    }

    private ProjectReferences Collect(ProjectState state, ProjectPath project)
    {
        ReferenceCollector collector = new();
        foreach (ProjectPath target in state.References.Targets)
        {
            collector.AddResolved(ProjectPath.Relative(solutionDirectory, target));
        }

        foreach (UnresolvedReference finding in state.Diagnostics.Findings)
        {
            collector.AddUnresolved(finding);
        }

        return collector.Build(project);
    }
}
