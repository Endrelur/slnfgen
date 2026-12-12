using SlnfGen.Contracts.Projects;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// What one project file holds: its references, and the facts that decide which Directory.Build files apply to it.
/// </summary>
/// <param name="References">The references the project file declares, resolved and unresolved.</param>
/// <param name="Facts">The facts that decide which Directory.Build files MSBuild imports for the project.</param>
internal sealed record ProjectScan(ProjectReferences References, ProjectFacts Facts);
