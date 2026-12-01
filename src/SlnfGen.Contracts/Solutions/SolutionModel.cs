using SlnfGen.Domain.Projects;

namespace SlnfGen.Contracts.Solutions;

/// <summary>
/// The projects that a solution lists, read once so that every filter works from the same snapshot.
/// </summary>
/// <param name="FullPath">The full path of the solution file.</param>
/// <param name="Directory">The folder that holds the solution file.</param>
/// <param name="Projects">The project files the solution lists, relative to Directory. Solution
/// folders are excluded.</param>
public sealed record SolutionModel(string FullPath, string Directory, IReadOnlyList<ProjectPath> Projects);
