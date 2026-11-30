using Shouldly;
using SlnfGen.Domain.Results;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Reads the outcome of a result in tests, failing with the error message when a success was expected.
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

    private static string DescribeFailure<T>(Result<T> result)
    {
        bool isFailure = result.TryGetError(out Error error);
        return isFailure ? $"Expected success but got {error.Code}: {error.Message}" : "Expected success.";
    }
}
