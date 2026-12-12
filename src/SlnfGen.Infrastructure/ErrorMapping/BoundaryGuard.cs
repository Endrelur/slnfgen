using Microsoft.VisualStudio.SolutionPersistence.Model;
using SlnfGen.Domain.Results;
using System.ComponentModel;
using System.Text.Json;
using System.Xml;

namespace SlnfGen.Infrastructure.ErrorMapping;

/// <summary>
/// Runs file, parsing, network and archive work at the Infrastructure boundary, and converts the known exception types
/// into failures. It is the only place in Infrastructure that catches exceptions, so callers see Result values only.
/// </summary>
internal static class BoundaryGuard
{
    private const string TimeLimitDetail = "did not finish before the time limit";

    /// <summary>
    /// Runs an operation that produces a value.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="failure">Describes the file and the failure code to use when the operation throws or produces nothing.</param>
    /// <param name="operation">The work to run. Returning null is reported as a failure with the same code.</param>
    /// <returns>The value, or the failure that describes what went wrong.</returns>
    public static Result<T> Run<T>(BoundaryFailure failure, Func<T?> operation)
    {
        try
        {
            T? value = operation();
            if (value is null)
            {
                return Failed<T>(failure, "does not contain any data.");
            }

            return Result.Success(value);
        }
        catch (Exception exception) when (IsKnownFailure(exception))
        {
            return Failed<T>(failure, DescribeFailure(exception, failure));
        }
    }

    /// <summary>
    /// Runs an operation that produces no value.
    /// </summary>
    /// <param name="failure">Describes the file and the failure code to use when the operation throws.</param>
    /// <param name="operation">The work to run.</param>
    /// <returns>Success, or the failure that describes what went wrong.</returns>
    public static Result RunAction(BoundaryFailure failure, Action operation)
    {
        Result<bool> outcome = Run(failure, () =>
        {
            operation();
            return true;
        });
        if (outcome.TryGetError(out Error error))
        {
            return Result.Failure(error);
        }

        return Result.Success();
    }

    private static bool IsKnownFailure(Exception exception)
    {
        return exception is JsonException or XmlException or SolutionException or IOException
            or UnauthorizedAccessException or NotSupportedException or ArgumentException or HttpRequestException
            or OperationCanceledException or InvalidDataException or Win32Exception;
    }

    private static string DescribeFailure(Exception exception, BoundaryFailure failure)
    {
        // A file outside the solution gets the generic phrase even for an XML error: the line and position would show that the
        // file exists and can be read.
        if (failure.RedactsDetail)
        {
            return BoundaryFailure.GenericDetail;
        }

        if (failure.RedactsXmlDetail && exception is XmlException redactedXml)
        {
            return $"is not valid XML at line {redactedXml.LineNumber}, position {redactedXml.LinePosition}.";
        }

        return exception switch
        {
            JsonException json => $"does not match the expected format{JsonFailureDetail.Of(json)}",
            XmlException xml => $"is not valid XML: {xml.Message}",
            SolutionException solution => $"could not be parsed: {solution.Message}",

            // A response that stops arriving fails with the time limit of the HTTP client, which is not a file problem.
            IOException { InnerException: OperationCanceledException } => TimeLimitDetail,
            IOException or UnauthorizedAccessException => $"could not be accessed: {exception.Message}",
            NotSupportedException or ArgumentException => $"has an unsupported path or format: {exception.Message}",
            HttpRequestException => $"could not be reached: {exception.Message}",

            // The caller tells a user's cancellation apart from a time limit, by looking at its own token.
            OperationCanceledException => TimeLimitDetail,
            InvalidDataException => $"is not a valid archive: {exception.Message}",
            Win32Exception => $"could not be started: {exception.Message}",
            _ => exception.Message,
        };
    }

    private static Result<T> Failed<T>(BoundaryFailure failure, string detail)
    {
        return failure.Fail<T>(detail);
    }
}
