using Shouldly;
using SlnfGen.Domain.Findings;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// States what a finding must look like in tests, so that a test reads as a rule, not as property checks.
/// </summary>
internal static class FindingAssertions
{
    /// <summary>
    /// Asserts that exactly one finding has the identifier, with the severity, and that its message names each part.
    /// </summary>
    /// <param name="findings">The findings to search.</param>
    /// <param name="id">The stable identifier of the finding.</param>
    /// <param name="severity">The severity the finding must have.</param>
    /// <param name="messageParts">Text that the message must contain.</param>
    public static void ShouldBeFinding(
        this IEnumerable<Finding> findings,
        string id,
        Severity severity,
        params string[] messageParts)
    {
        Finding finding = ResultAssertions.WithId(findings, id).Single();
        finding.Severity.ShouldBe(severity);
        foreach (string messagePart in messageParts)
        {
            finding.Message.ShouldContain(messagePart);
        }
    }
}
