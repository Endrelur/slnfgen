namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A construct that is not evaluated, such as an item list or metadata reference, with the reason.
/// </summary>
/// <param name="Reason">Why the construct is not evaluated.</param>
internal sealed record UnsupportedSegment(string Reason) : TemplateSegment;
