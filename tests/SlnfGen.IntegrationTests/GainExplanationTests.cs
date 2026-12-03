using Shouldly;
using SlnfGen.IntegrationTests.Support;
using Xunit;

namespace SlnfGen.IntegrationTests;

/// <summary>
/// Hand-made cases of the rule that explains a gained member (accuracy-gaps T3, scenario 70): the reference closure, or a GEN010 edge whose
/// project is in the start's closure and whose target is the member or has it in its closure. The last cases are the negative ones: a gain
/// that no GEN010 edge explains must fail the pinned check.
/// </summary>
public sealed class GainExplanationTests
{
    [Fact]
    public void GainInTheReferenceClosure_IsExplained()
    {
        Dictionary<string, HashSet<string>> closures = Closures(["S", "S", "A"]);

        GainExplanation.IsExplained("S", "A", new HashSet<string>(["A"], StringComparer.Ordinal), closures, []).ShouldBeTrue();
    }

    [Fact]
    public void GainThatIsTheTargetOfAnEdgeFromTheStart_IsExplained()
    {
        // src/S reaches src/P, and src/P references src/W under windows only: W is a gain of S that GEN010 explains.
        Dictionary<string, HashSet<string>> closures = Closures(["S", "S", "P"], ["P", "P"], ["W", "W"]);
        OperatingSystemEdge[] edges = [new("P", "W")];

        GainExplanation.IsExplained("S", "W", new HashSet<string>(StringComparer.Ordinal), closures, edges).ShouldBeTrue();
    }

    [Fact]
    public void GainInTheClosureOfTheTargetOfAnEdge_IsExplained()
    {
        // The edge P -> T is windows-only, and T references Q under every system: S gains Q through the edge.
        Dictionary<string, HashSet<string>> closures = Closures(["S", "S", "P"], ["P", "P"], ["T", "T", "Q"], ["Q", "Q"]);
        OperatingSystemEdge[] edges = [new("P", "T")];

        GainExplanation.IsExplained("S", "Q", new HashSet<string>(StringComparer.Ordinal), closures, edges).ShouldBeTrue();
    }

    [Fact]
    public void GainWithNoEdge_IsNotExplained()
    {
        // The negative case: S gains X, nothing in the reference has it, and no GEN010 edge names it. The pinned check must fail on it.
        Dictionary<string, HashSet<string>> closures = Closures(["S", "S"], ["X", "X"]);

        GainExplanation.IsExplained("S", "X", new HashSet<string>(StringComparer.Ordinal), closures, []).ShouldBeFalse();
    }

    [Fact]
    public void GainWhoseEdgeStartsOutsideTheStartsClosure_IsNotExplained()
    {
        // The edge Z -> X exists, but Z is not in the closure of S, so S's gain of X is not explained by it.
        Dictionary<string, HashSet<string>> closures = Closures(["S", "S"], ["Z", "Z"], ["X", "X"]);
        OperatingSystemEdge[] edges = [new("Z", "X")];

        GainExplanation.IsExplained("S", "X", new HashSet<string>(StringComparer.Ordinal), closures, edges).ShouldBeFalse();
    }

    [Fact]
    public void GainNotInTheTargetsClosure_IsNotExplained()
    {
        // The edge P -> T exists and P is in S's closure, but T's closure has no X: the gain of X is not explained.
        Dictionary<string, HashSet<string>> closures = Closures(["S", "S", "P"], ["P", "P"], ["T", "T"], ["X", "X"]);
        OperatingSystemEdge[] edges = [new("P", "T")];

        GainExplanation.IsExplained("S", "X", new HashSet<string>(StringComparer.Ordinal), closures, edges).ShouldBeFalse();
    }

    /// <summary>
    /// Builds the closures of the starts: each array is a start, followed by the members of its closure.
    /// </summary>
    private static Dictionary<string, HashSet<string>> Closures(params string[][] starts)
    {
        var closures = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (string[] start in starts)
        {
            closures[start[0]] = [.. start[1..]];
        }

        return closures;
    }
}
