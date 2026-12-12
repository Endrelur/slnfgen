using SlnfGen.Domain.Projects;

namespace SlnfGen.Contracts.Projects;

/// <summary>
/// The input for reading one project file's references.
/// </summary>
/// <param name="SolutionDirectory">The folder of the solution. The project path is relative to it.</param>
/// <param name="Project">The project whose references are read.</param>
/// <param name="Properties">Text substituted for <c>$(Name)</c> in reference paths, exactly as given.</param>
/// <param name="SolutionProjects">The projects of the solution relative to its folder. A wildcard matches a reference only when
/// the matched file is one of them; null keeps every match.</param>
public sealed record ProjectReadRequest(
    string SolutionDirectory,
    ProjectPath Project,
    IReadOnlyDictionary<string, string> Properties,
    IReadOnlySet<ProjectPath>? SolutionProjects = null);
