using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Application.Solutions;

/// <summary>
/// The dependency graph of each solution a run uses, with the findings made while reading them.
/// </summary>
/// <param name="GraphsBySolution">The graph of each solution, keyed by the full path of the solution file.</param>
/// <param name="Findings">Warnings and errors found while reading the solutions and their project files.</param>
internal sealed record SolutionGraphSet(
    IReadOnlyDictionary<ProjectPath, ProjectGraph> GraphsBySolution,
    IReadOnlyList<Finding> Findings);
