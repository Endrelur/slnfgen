namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The files that one wildcard import matched outside the solution folder. A failure to read one of them is reported once, for
/// the import, with the pattern and the count of matched files and without their names, so that a report does not list a folder
/// outside the repository (security review F4).
/// </summary>
/// <param name="ImporterPath">The full path of the file that holds the import.</param>
/// <param name="Line">The line of the import.</param>
/// <param name="Pattern">The import path as written after its properties are expanded.</param>
/// <param name="Count">The number of files that the pattern matched outside the solution folder.</param>
internal sealed record OutsideWildcardImport(string ImporterPath, int Line, string Pattern, int Count);
