using SlnfGen.Application.Solutions;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Doctor;

/// <summary>
/// The outcome of reading one solution and building its graph, before the filters that use it are attached.
/// </summary>
/// <param name="Model">The projects the solution lists, or the failure that stopped reading it.</param>
/// <param name="Graph">The dependency graph, or null when it could not be built.</param>
/// <param name="LoadFindings">The findings made while building the graph.</param>
internal sealed record SolutionLoadOutcome(
    Result<SolutionModel> Model,
    ProjectGraph? Graph,
    IReadOnlyList<Finding> LoadFindings)
{
    /// <summary>
    /// Combines the read of a solution's projects with the build of its graph. A solution that could not be read
    /// reports no graph error, because the read failure already explains why there is no graph.
    /// </summary>
    /// <param name="solutionPath">The full path of the solution.</param>
    /// <param name="model">The result of reading the solution's projects.</param>
    /// <param name="graphs">The result of building the graph, which fails only when the model was read.</param>
    /// <returns>The outcome of loading the solution.</returns>
    public static SolutionLoadOutcome Create(
        ProjectPath solutionPath,
        Result<SolutionModel> model,
        Result<SolutionGraphSet> graphs)
    {
        return new SolutionLoadOutcome(
            Model: model,
            Graph: GraphOf(solutionPath, graphs),
            LoadFindings: LoadFindingsOf(solutionPath, model, graphs));
    }

    private static ProjectGraph? GraphOf(ProjectPath solutionPath, Result<SolutionGraphSet> graphs)
    {
        return graphs.Match<ProjectGraph?>(
            onSuccess: built => built.GraphsBySolution[solutionPath],
            onFailure: error => null);
    }

    private static IReadOnlyList<Finding> LoadFindingsOf(
        ProjectPath solutionPath,
        Result<SolutionModel> model,
        Result<SolutionGraphSet> graphs)
    {
        if (model.IsFailure)
        {
            return [];
        }

        return graphs.Match<IReadOnlyList<Finding>>(
            onSuccess: built => built.Findings,
            onFailure: error => [GraphNotBuilt(solutionPath, error)]);
    }

    private static Finding GraphNotBuilt(ProjectPath solutionPath, Error error)
    {
        return new Finding(
            Id: GraphCheck.FindingId,
            Severity: Severity.Error,
            Message: $"The dependency graph of '{solutionPath}' could not be built: {error.Message}",
            Hint: "The solution's projects cannot be combined into one graph. Check the solution file.");
    }
}
