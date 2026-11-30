namespace SlnfGen.Domain.Projects;

/// <summary>
/// A project reference that could not become a project path, kept so the user can see what was skipped and why.
/// </summary>
/// <param name="Include">The reference text as written in the project file.</param>
/// <param name="Reason">Why the reference could not be resolved.</param>
public sealed record UnresolvedReference(string Include, string Reason);
