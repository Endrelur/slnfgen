using Shouldly;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Results;

namespace SlnfGen.TestSupport;

/// <summary>
/// Reads the outcome of a result in tests, failing with a clear message when it is not the expected outcome. Every test
/// project links this file, so a failure reads the same in every project.
/// </summary>
internal static class ResultAssertions
{
    /// <summary>
    /// Asserts that a result succeeded and returns its value.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="result">The result to read.</param>
    /// <returns>The value of the successful result.</returns>
    public static T ValueOf<T>(Result<T> result)
    {
        bool isSuccess = result.TryGetValue(out T? value);
        isSuccess.ShouldBeTrue(customMessage: DescribeFailure(result));
        return value!;
    }

    /// <summary>
    /// Asserts that a result failed and returns its error.
    /// </summary>
    /// <typeparam name="T">The type of the value the result would have carried.</typeparam>
    /// <param name="result">The result to read.</param>
    /// <returns>The error of the failed result.</returns>
    public static Error ErrorOf<T>(Result<T> result)
    {
        bool isFailure = result.TryGetError(out Error error);
        isFailure.ShouldBeTrue(customMessage: "The operation succeeded where a failure was expected.");
        return error;
    }

    /// <summary>
    /// Asserts that a result without a value failed and returns its error.
    /// </summary>
    /// <param name="result">The result to read.</param>
    /// <returns>The error of the failed result.</returns>
    public static Error ErrorOf(Result result)
    {
        bool isFailure = result.TryGetError(out Error error);
        isFailure.ShouldBeTrue(customMessage: "The operation succeeded where a failure was expected.");
        return error;
    }

    /// <summary>
    /// Asserts that a result without a value succeeded.
    /// </summary>
    /// <param name="result">The result to check.</param>
    public static void ShouldSucceed(Result result)
    {
        bool isFailure = result.TryGetError(out Error error);
        isFailure.ShouldBeFalse(customMessage: $"Expected success but got {error.Code}: {error.Message}");
    }

    /// <summary>
    /// Asserts that a result failed because the user cancelled the run.
    /// </summary>
    /// <typeparam name="T">The type of the value the result would have carried.</typeparam>
    /// <param name="result">The result to check.</param>
    public static void ShouldBeCancelled<T>(this Result<T> result)
    {
        Error error = ErrorOf(result);
        error.Code.ShouldBe(ErrorCode.Cancelled);
        error.Message.ShouldBe("Cancelled");
    }

    /// <summary>
    /// Selects the findings that carry an identifier.
    /// </summary>
    /// <param name="findings">The findings to search.</param>
    /// <param name="id">The identifier to match.</param>
    /// <returns>The matching findings in their original order.</returns>
    public static IReadOnlyList<Finding> WithId(IEnumerable<Finding> findings, string id)
    {
        return findings.Where(finding => string.Equals(finding.Id, id, StringComparison.Ordinal)).ToList();
    }

    private static string DescribeFailure<T>(Result<T> result)
    {
        bool isFailure = result.TryGetError(out Error error);
        return isFailure ? $"Expected success but got {error.Code}: {error.Message}" : "Expected success.";
    }
}
