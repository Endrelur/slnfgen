namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A parsed file: a project or an imported file. Its statements are in document order.
/// </summary>
/// <param name="FullPath">The full path of the file.</param>
/// <param name="Body">The statements of the root element, in document order.</param>
/// <param name="BuildTimeReferences">The number of ProjectReference items inside Target elements, which are built, not evaluated.</param>
internal sealed record ProjectDocument(string FullPath, IReadOnlyList<Statement> Body, int BuildTimeReferences);
