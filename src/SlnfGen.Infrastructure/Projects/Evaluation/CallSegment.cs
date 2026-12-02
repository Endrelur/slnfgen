namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A property function call, written as <c>$([Class]::Method(...))</c> or <c>$(Property.Method(...))</c>.
/// </summary>
/// <param name="Call">The call.</param>
internal sealed record CallSegment(FunctionCall Call) : TemplateSegment;
