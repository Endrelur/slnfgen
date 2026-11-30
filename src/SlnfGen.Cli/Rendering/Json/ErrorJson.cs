using SlnfGen.Domain.Results;

namespace SlnfGen.Cli.Rendering.Json;

/// <summary>
/// The error inside a failure document.
/// </summary>
/// <param name="Code">The error category in lower case, such as confignotfound.</param>
/// <param name="Message">The sentence that explains the failure.</param>
/// <param name="Path">The file or folder the failure is about, or null when none applies.</param>
internal sealed record ErrorJson(string Code, string Message, string? Path)
{
    /// <summary>
    /// Converts an error to its JSON shape.
    /// </summary>
    /// <param name="error">The error to convert.</param>
    /// <returns>The JSON shape of the error.</returns>
    public static ErrorJson From(Error error)
    {
        return new ErrorJson(Code: EnumNames.Lower(error.Code), Message: error.Message, Path: error.Path);
    }
}
