using SlnfGen.Contracts.Init;

namespace SlnfGen.Cli.Rendering.Init;

/// <summary>
/// Writes the result of an init run in one output format.
/// </summary>
internal interface IInitReportRenderer : IFormatRenderer
{
    /// <summary>
    /// Writes the result.
    /// </summary>
    /// <param name="result">The files that init created.</param>
    /// <param name="options">What the output shows.</param>
    void Render(InitResult result, RenderOptions options);
}
