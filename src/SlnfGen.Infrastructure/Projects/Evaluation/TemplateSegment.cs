namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// One piece of a value text that is parsed once: literal text, a property reference, a function call, or a construct the
/// evaluator does not support.
/// </summary>
internal abstract record TemplateSegment;
