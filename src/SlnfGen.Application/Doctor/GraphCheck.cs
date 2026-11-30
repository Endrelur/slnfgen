namespace SlnfGen.Application.Doctor;

/// <summary>
/// Reports the dependency graph problems of each solution. Its finding identifier is referenced by the loader.
/// </summary>
internal sealed class GraphCheck
{
    /// <summary>
    /// The identifier of the findings this check raises.
    /// </summary>
    public const string FindingId = "DOC030";
}
