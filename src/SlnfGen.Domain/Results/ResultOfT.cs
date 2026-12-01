using System.Diagnostics.CodeAnalysis;

namespace SlnfGen.Domain.Results;

/// <summary>
/// Reports either a value from a successful operation or the error that stopped it.
/// </summary>
/// <typeparam name="T">The type of the value produced on success.</typeparam>
/// <remarks>
/// The constructor is private. A success always holds a non-null value and a failure always holds an error, so
/// callers cannot read a value that does not exist.
/// </remarks>
public sealed class Result<T>
{
    private const string NullValueMessage = "The operation succeeded without producing a value.";

    private readonly T? value;
    private readonly Error? error;

    private Result(T? value, Error? error)
    {
        this.value = value;
        this.error = error;
    }

    /// <summary>
    /// Gets a value that is true when the operation succeeded.
    /// </summary>
    public bool IsSuccess => error is null;

    /// <summary>
    /// Gets a value that is true when the operation failed.
    /// </summary>
    public bool IsFailure => error is not null;

    /// <summary>
    /// Gets the value when the operation succeeded.
    /// </summary>
    /// <param name="result">The value on success; the default value on failure.</param>
    /// <returns>True when the operation succeeded.</returns>
    public bool TryGetValue([MaybeNullWhen(false)] out T result)
    {
        if (error is null)
        {
            result = value!;
            return true;
        }

        result = default;
        return false;
    }

    /// <summary>
    /// Gets the error when the operation failed.
    /// </summary>
    /// <param name="failure">The error on failure; the default value on success.</param>
    /// <returns>True when the operation failed.</returns>
    public bool TryGetError([MaybeNullWhen(false)] out Error failure)
    {
        if (error is Error existingError)
        {
            failure = existingError;
            return true;
        }

        failure = default;
        return false;
    }

    /// <summary>
    /// Produces one value from either outcome.
    /// </summary>
    /// <typeparam name="TOut">The type produced by both branches.</typeparam>
    /// <param name="onSuccess">Runs with the value when the operation succeeded.</param>
    /// <param name="onFailure">Runs with the error when the operation failed.</param>
    /// <returns>The value produced by the branch that ran.</returns>
    public TOut Match<TOut>(Func<T, TOut> onSuccess, Func<Error, TOut> onFailure)
    {
        if (error is Error existingError)
        {
            return onFailure(existingError);
        }

        return onSuccess(value!);
    }

    /// <summary>
    /// Transforms the value when the operation succeeded, and passes a failure through unchanged.
    /// </summary>
    /// <typeparam name="TOut">The type of the transformed value.</typeparam>
    /// <param name="map">The transformation. A null result turns the outcome into an <see cref="ErrorCode.Unexpected"/> failure.</param>
    /// <returns>The transformed value, or this failure.</returns>
    public Result<TOut> Map<TOut>(Func<T, TOut> map)
    {
        if (error is Error existingError)
        {
            return Result<TOut>.CreateFailure(existingError);
        }

        TOut mappedValue = map(value!);
        return Result.Success(mappedValue);
    }

    /// <summary>
    /// Continues with another operation when this one succeeded, and passes a failure through unchanged.
    /// </summary>
    /// <typeparam name="TOut">The type of the value the next operation produces.</typeparam>
    /// <param name="bind">The operation to run with the value.</param>
    /// <returns>The result of <paramref name="bind"/>, or this failure.</returns>
    public Result<TOut> Bind<TOut>(Func<T, Result<TOut>> bind)
    {
        if (error is Error existingError)
        {
            return Result<TOut>.CreateFailure(existingError);
        }

        return bind(value!);
    }

    internal static Result<T> CreateSuccess(T value)
    {
        if (value is null)
        {
            Error missingValue = new(Code: ErrorCode.Unexpected, Message: NullValueMessage, Path: null);
            return CreateFailure(missingValue);
        }

        return new Result<T>(value: value, error: null);
    }

    internal static Result<T> CreateFailure(Error error)
    {
        return new Result<T>(value: default, error: error);
    }
}
