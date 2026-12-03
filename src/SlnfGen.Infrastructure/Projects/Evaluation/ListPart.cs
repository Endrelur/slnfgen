namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// One part of a text that reads item lists: a whole list, a list expression that is not evaluated, or other text.
/// </summary>
/// <param name="Text">The part as written, trimmed.</param>
/// <param name="ListName">The name of the list when the part is exactly <c>@(Name)</c>, otherwise null.</param>
/// <param name="IsUndecided">True for a transform, a separator argument or a list glued to other text.</param>
internal readonly record struct ListPart(string Text, string? ListName, bool IsUndecided);
