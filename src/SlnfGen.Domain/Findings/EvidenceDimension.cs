namespace SlnfGen.Domain.Findings;

/// <summary>
/// A dimension of the evaluation and the values that the construct depends on.
/// </summary>
/// <param name="Name">The dimension, one of the names that the evaluation produces (see <see cref="OperatingSystem"/>).</param>
/// <param name="Values">The values of the dimension, sorted.</param>
public sealed record EvidenceDimension(string Name, IReadOnlyList<string> Values)
{
    /// <summary>
    /// The operating systems that a GEN010 edge is kept under, named as the operatingSystems configuration key names them.
    /// The evaluation produces no other dimension name in this version.
    /// </summary>
    public const string OperatingSystem = "operatingSystem";
}
