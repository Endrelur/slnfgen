namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A Choose element, with its When branches in order and its Otherwise branch, if any.
/// </summary>
/// <param name="Whens">The When branches, in document order.</param>
/// <param name="Otherwise">The statements of the Otherwise branch, or null.</param>
/// <param name="Line">The line of the element.</param>
internal sealed record ChooseStatement(IReadOnlyList<Branch> Whens, IReadOnlyList<Statement>? Otherwise, int Line)
    : Statement(Line);
