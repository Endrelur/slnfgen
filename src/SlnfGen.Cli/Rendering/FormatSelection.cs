namespace SlnfGen.Cli.Rendering;

/// <summary>
/// Picks the renderer for the requested format, so that no command repeats the choice between formats.
/// </summary>
internal static class FormatSelection
{
    /// <summary>
    /// Finds the renderer that writes the requested format.
    /// </summary>
    /// <typeparam name="TRenderer">The kind of renderer that is chosen between.</typeparam>
    /// <param name="renderers">Every renderer of that kind that is registered, one per format.</param>
    /// <param name="format">The format the user asked for.</param>
    /// <returns>The renderer for the format.</returns>
    public static TRenderer Pick<TRenderer>(IEnumerable<TRenderer> renderers, OutputFormat format)
        where TRenderer : IFormatRenderer
    {
        return renderers.Single(renderer => renderer.Format == format);
    }
}
