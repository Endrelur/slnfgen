using SlnfGen.Domain.Projects;

namespace SlnfGen.Contracts.Projects;

/// <summary>
/// The references of one project as read from its file, split into those that were resolved and those that were not.
/// </summary>
/// <param name="Project">The project the references belong to.</param>
/// <param name="Resolved">The referenced project paths, relative to the solution directory.</param>
/// <param name="Unresolved">References that could not be turned into a path, each with the reason.</param>
/// <param name="Facts">Facts about the constructs of the project, which the evidence of a finding names. They are not findings.</param>
public sealed record ProjectReferences(
    ProjectPath Project,
    IReadOnlyList<ProjectPath> Resolved,
    IReadOnlyList<UnresolvedReference> Unresolved,
    IReadOnlyList<ReferenceFact>? Facts = null);
