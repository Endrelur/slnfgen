namespace SlnfGen.Domain.Projects;

/// <summary>
/// A project reference that could not become a project path, kept so the user can see what was skipped and why.
/// </summary>
/// <param name="Include">The reference text as written in the project file.</param>
/// <param name="Reason">Why the reference could not be resolved.</param>
/// <param name="Kind">The kind of reference, which decides the severity of the finding that reports it.</param>
public sealed record UnresolvedReference(string Include, string Reason, UnresolvedReferenceKind Kind);
