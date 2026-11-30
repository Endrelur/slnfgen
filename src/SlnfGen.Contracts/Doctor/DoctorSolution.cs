using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Contracts.Doctor;

/// <summary>
/// One solution as doctor loaded it: its project list, its dependency graph and the filters that use it.
/// </summary>
/// <param name="SolutionPath">The full path of the solution file.</param>
/// <param name="Model">The projects the solution lists, or the failure that stopped reading it.</param>
/// <param name="Graph">The dependency graph, or null when the solution or its projects could not be loaded.</param>
/// <param name="LoadFindings">The findings from building the graph, such as references outside the solution.</param>
/// <param name="Filters">The filters that use this solution, in configuration order.</param>
public sealed record DoctorSolution(
    string SolutionPath,
    Result<SolutionModel> Model,
    ProjectGraph? Graph,
    IReadOnlyList<Finding> LoadFindings,
    IReadOnlyList<DoctorFilter> Filters);
