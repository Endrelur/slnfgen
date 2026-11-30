using SlnfGen.Domain.Results;

namespace SlnfGen.Cli.Rendering.Failure;

/// <summary>
/// Shows an error that stopped a command, in one output format.
/// </summary>
internal interface IFailureRenderer : IFormatRenderer
{
    /// <summary>
    /// Writes the error.
    /// </summary>
    /// <param name="error">The error that stopped the command.</param>
    void Render(Error error);
}
