namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A parsed property function call.
/// </summary>
/// <param name="ClassName">The class of a static call such as MSBuild, or null for a call on a property.</param>
/// <param name="Property">The property that a call on a property reads, or null for a static call.</param>
/// <param name="Method">The method name.</param>
/// <param name="Arguments">The arguments, each a template of its own.</param>
/// <param name="Receiver">The value that a method is called on in a chain, such as X.TrimEnd() in X.TrimEnd().ToLowerInvariant(), or null.</param>
/// <param name="IsMember">True for a static member written without parentheses, such as OSPlatform::Windows.</param>
internal sealed record FunctionCall(
    string? ClassName,
    string? Property,
    string Method,
    IReadOnlyList<Template> Arguments,
    Template? Receiver = null,
    bool IsMember = false)
{
    /// <summary>
    /// Gets a value that tells whether the call is an operating-system function, which makes the operating-system dimension enumerated.
    /// </summary>
    public bool ReadsOperatingSystem => OperatingSystemFunctions.Reads(this);
}
