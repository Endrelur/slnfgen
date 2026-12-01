using System.Diagnostics.CodeAnalysis;
using Xunit;

namespace SlnfGen.IntegrationTests.Performance;

/// <summary>
/// The xUnit collection for the performance guard. It is not run in parallel with other collections, so that no other test
/// competes for the processor or the allocator while the guard measures.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
[SuppressMessage("Design", "CA1515", Justification = "xUnit requires a collection definition class to be public.")]
public static class PerformanceGroup
{
    /// <summary>
    /// The name of the collection, which the guard test classes refer to.
    /// </summary>
    public const string Name = "Performance";
}
