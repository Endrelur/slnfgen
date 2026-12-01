using SlnfGen.Domain.Results;

namespace SlnfGen.Cli.Rendering.Json;

/// <summary>
/// The JSON document that a failed command writes, with the error under one key so that scripts can detect it.
/// </summary>
/// <param name="Error">The error that stopped the command.</param>
internal sealed record ErrorDocument(ErrorJson Error)
{
    /// <summary>
    /// Converts an error to its JSON document.
    /// </summary>
    /// <param name="error">The error to convert.</param>
    /// <returns>The JSON document.</returns>
    public static ErrorDocument From(Error error)
    {
        return new ErrorDocument(ErrorJson.From(error));
    }
}
