using Microsoft.VisualStudio.SolutionPersistence.Model;
using SlnfGen.Domain.Results;
using System.Text.Json;
using System.Xml;

namespace SlnfGen.Infrastructure.ErrorMapping;

/// <summary>
/// Runs file, parsing and external-library work at the Infrastructure boundary, and converts the known exception types
/// into failures. It is the only place in Infrastructure that catches exceptions, so callers see Result values only.
/// </summary>
internal static class BoundaryGuard
{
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
        catch (JsonException exception)
        {
            return Failed<T>(failure, $"does not match the expected format{JsonFailureDetail.Of(exception)}");
        }
        catch (XmlException exception)
        {
            return Failed<T>(failure, $"is not valid XML: {exception.Message}");
        }
        catch (SolutionException exception)
        {
            return Failed<T>(failure, $"could not be parsed: {exception.Message}");
        }
        catch (IOException exception)
        {
            return Failed<T>(failure, $"could not be accessed: {exception.Message}");
        }
        catch (UnauthorizedAccessException exception)
        {
            return Failed<T>(failure, $"could not be accessed: {exception.Message}");
        }
        catch (NotSupportedException exception)
        {
            return Failed<T>(failure, $"has an unsupported path or format: {exception.Message}");
        }
        catch (ArgumentException exception)
        {
            return Failed<T>(failure, $"has an unsupported path or format: {exception.Message}");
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

    private static Result<T> Failed<T>(BoundaryFailure failure, string detail)
    {
        string message = $"{failure.Description} '{failure.Path}' {detail}";
        return Result.Failure<T>(new Error(Code: failure.Code, Message: message, Path: failure.Path));
    }
}
