namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Holds the bounds on what one imported file costs, so that a hostile file cannot exhaust the reader.
/// </summary>
internal static class ImportLimits
{
    /// <summary>
    /// The most Import elements that one file is read for. The elements after the bound are ignored, and a warning says so.
    /// </summary>
    public const int ImportsPerFile = 1000;

    /// <summary>
    /// The reason of the warning for a file with more Import elements than <see cref="ImportsPerFile"/>.
    /// </summary>
    public const string TooManyImportsReason = "has more than 1000 Import elements: the first 1000 are read and the rest are ignored";
}
