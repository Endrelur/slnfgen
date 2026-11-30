using SlnfGen.Domain.Results;

namespace SlnfGen.Infrastructure.Configuration;

/// <summary>
/// Creates the configuration failures, so that every rule reports the same error code and the file it was read from.
/// </summary>
internal static class ConfigErrors
{
    /// <summary>
    /// Creates a failed result for a configuration rule that the file breaks.
    /// </summary>
    /// <typeparam name="T">The type the result would have carried.</typeparam>
    /// <param name="message">A sentence that names the filter or field and tells the user how to fix it.</param>
    /// <param name="configPath">The configuration file that was read.</param>
    /// <returns>A failed result with the configuration-invalid code.</returns>
    public static Result<T> Invalid<T>(string message, string configPath)
    {
        return Result.Failure<T>(new Error(Code: ErrorCode.ConfigInvalid, Message: message, Path: configPath));
    }
}
