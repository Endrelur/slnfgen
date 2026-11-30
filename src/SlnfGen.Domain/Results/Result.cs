using System.Diagnostics.CodeAnalysis;

namespace SlnfGen.Domain.Results;

/// <summary>
/// Reports whether an operation without a return value succeeded, or the error that stopped it.
/// </summary>
/// <remarks>
/// The constructor is private and the error is only set on failure, so a success never carries an error and a
/// failure never lacks one. The static factories on this class are the way to create results.
/// </remarks>
public sealed class Result
{
    private readonly Error? error;

    private Result(Error? error)
    {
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
    /// Creates a successful result for an operation that returns nothing.
    /// </summary>
    /// <returns>A successful result.</returns>
    public static Result Success()
    {
        return new Result(error: null);
    }

    /// <summary>
    /// Creates a successful result that carries a value.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value. A null value turns the result into an <see cref="ErrorCode.Unexpected"/> failure.</param>
    /// <returns>A successful result, or a failure when the value is null.</returns>
    public static Result<T> Success<T>(T value)
    {
        return Result<T>.CreateSuccess(value);
    }

    /// <summary>
    /// Creates a failed result for an operation that returns nothing.
    /// </summary>
    /// <param name="error">The error that stopped the operation.</param>
    /// <returns>A failed result.</returns>
    public static Result Failure(Error error)
    {
        return new Result(error);
    }

    /// <summary>
    /// Creates a failed result for an operation that returns a value.
    /// </summary>
    /// <typeparam name="T">The type the operation would have returned.</typeparam>
    /// <param name="error">The error that stopped the operation.</param>
    /// <returns>A failed result.</returns>
    public static Result<T> Failure<T>(Error error)
    {
        return Result<T>.CreateFailure(error);
    }

    /// <summary>
    /// Creates a result from a value. A null value becomes an <see cref="ErrorCode.Unexpected"/> failure.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value.</param>
    /// <returns>A successful result, or a failure when the value is null.</returns>
    public static Result<T> FromValue<T>(T value)
    {
        return Result<T>.CreateSuccess(value);
    }

    /// <summary>
    /// Creates a failed result from an error. Use this where the implicit conversion from <see cref="Error"/> is
    /// not wanted.
    /// </summary>
    /// <param name="error">The error.</param>
    /// <returns>A failed result.</returns>
    public static Result FromError(Error error)
    {
        return Failure(error);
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
    /// <param name="onSuccess">Runs when the operation succeeded.</param>
    /// <param name="onFailure">Runs with the error when the operation failed.</param>
    /// <returns>The value produced by the branch that ran.</returns>
    public TOut Match<TOut>(Func<TOut> onSuccess, Func<Error, TOut> onFailure)
    {
        if (error is Error existingError)
        {
            return onFailure(existingError);
        }

        return onSuccess();
    }

    /// <summary>
    /// Continues with another operation when this one succeeded, and passes a failure through unchanged.
    /// </summary>
    /// <param name="next">The operation to run after success.</param>
    /// <returns>The result of <paramref name="next"/>, or this failure.</returns>
    public Result Bind(Func<Result> next)
    {
        if (error is Error existingError)
        {
            return Failure(existingError);
        }

        return next();
    }

    /// <summary>
    /// Lets an error be returned directly from a method that returns <see cref="Result"/>.
    /// </summary>
    /// <param name="error">The error.</param>
    public static implicit operator Result(Error error)
    {
        return FromError(error);
    }
}
