namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A statement of a project or imported file that the evaluator acts on, with the line it starts on.
/// </summary>
/// <param name="Line">The line of the element, or 0 when the statement was added by the evaluator.</param>
internal abstract record Statement(int Line);
