namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A parsed file: a project or an imported file. Its statements are in document order.
/// </summary>
/// <param name="FullPath">The full path of the file.</param>
/// <param name="Body">The statements of the root element, in document order.</param>
/// <param name="IgnoredImports">The number of Import elements after the first 1,000, which were not parsed.</param>
internal sealed record ProjectDocument(string FullPath, IReadOnlyList<Statement> Body, int IgnoredImports = 0);
