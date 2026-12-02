namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A parsed property function call.
/// </summary>
/// <param name="ClassName">The class of a static call such as MSBuild, or null for a call on a property.</param>
/// <param name="Property">The property that a call on a property reads, or null for a static call.</param>
/// <param name="Method">The method name.</param>
/// <param name="Arguments">The arguments, each a template of its own.</param>
internal sealed record FunctionCall(string? ClassName, string? Property, string Method, IReadOnlyList<Template> Arguments);
