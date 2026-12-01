namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// One statement that is evaluated in the item pass, with the file it is in and the condition that held around it.
/// </summary>
/// <param name="Statement">The item group or item.</param>
/// <param name="File">The file that holds the statement.</param>
/// <param name="Ambient">The verdict of the conditions that enclose the statement in the property pass.</param>
internal readonly record struct DeferredItem(Statement Statement, SourceFile File, Verdict Ambient);
