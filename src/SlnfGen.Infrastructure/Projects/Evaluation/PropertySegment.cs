namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A reference to a property, written as <c>$(Name)</c>.
/// </summary>
/// <param name="Name">The property name.</param>
internal sealed record PropertySegment(string Name) : TemplateSegment;
