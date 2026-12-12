using Shouldly;
using SlnfGen.Infrastructure.Projects.Evaluation;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Pins the production cap of a wildcard: the number of files that one pattern may match before it stops with a warning. The
/// cap is the number that the specification and the documentation name, so a change of it is a change of the contract.
/// </summary>
public sealed class WildcardCapTests
{
    [Fact]
    public void DefaultMaxMatches_IsFiftyThousand()
    {
        WildcardExpander.DefaultMaxMatches.ShouldBe(50_000);
    }
}
