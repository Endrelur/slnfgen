using Shouldly;
using SlnfGen.Domain.Findings;
using SlnfGen.TestSupport;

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

    /// <summary>
    /// Asserts that a finding has a hint and that the hint contains the given text.
    /// </summary>
    /// <param name="finding">The finding to check.</param>
    /// <param name="text">Text that the hint must contain.</param>
    public static void ShouldHaveHintContaining(this Finding finding, string text)
    {
        finding.Hint.ShouldNotBeNull().ShouldContain(text);
    }

    /// <summary>
    /// Asserts that at least one finding has the severity and the exact message.
    /// </summary>
    /// <param name="findings">The findings to search.</param>
    /// <param name="severity">The severity the finding must have.</param>
    /// <param name="message">The exact message the finding must have.</param>
    public static void ShouldContainFinding(this IEnumerable<Finding> findings, Severity severity, string message)
    {
        bool found = findings.Any(finding =>
            finding.Severity == severity
            && string.Equals(finding.Message, message, StringComparison.Ordinal));
        found.ShouldBeTrue(customMessage: $"No {severity} finding has the message '{message}'.");
    }

    /// <summary>
    /// Lists the identifiers of findings in their order.
    /// </summary>
    /// <param name="findings">The findings to list.</param>
    /// <returns>The identifiers.</returns>
    public static string[] IdsOf(this IEnumerable<Finding> findings)
    {
        return findings.Select(finding => finding.Id).ToArray();
    }

    /// <summary>
    /// Lists the identifiers of the findings that have error severity.
    /// </summary>
    /// <param name="findings">The findings to search.</param>
    /// <returns>The identifiers of the errors, in order.</returns>
    public static string[] ErrorIdsOf(this IEnumerable<Finding> findings)
    {
        return findings.Where(finding => finding.Severity == Severity.Error).Select(finding => finding.Id).ToArray();
    }

    /// <summary>
    /// Asserts that no finding carries any of the given identifiers.
    /// </summary>
    /// <param name="findings">The findings to search.</param>
    /// <param name="ids">The identifiers that must not appear.</param>
    public static void ShouldHaveNoFindingWithId(this IEnumerable<Finding> findings, params string[] ids)
    {
        findings.IdsOf().Intersect(ids, StringComparer.Ordinal).ShouldBeEmpty();
    }
}
