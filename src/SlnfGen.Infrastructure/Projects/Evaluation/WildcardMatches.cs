namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The files that one wildcard matched on disk, in ordinal order, and whether the match stopped at the limit.
/// </summary>
/// <param name="Files">The full paths of the matched files, sorted. Empty when the match was capped.</param>
/// <param name="Capped">True when more files matched than the limit, so the pattern adds no file.</param>
/// <param name="TooComplex">True when the pattern or an exclude has more segments than the matcher takes, so the disk was not
/// read and the pattern adds no file.</param>
/// <param name="Links">The number of matching names that are symbolic links; they are not read, and the walk does not follow them.</param>
/// <param name="StopReason">Why the walk stopped before it read every folder it would reach, as the end of a sentence about the
/// pattern; null when it did not stop. A stopped walk adds no file.</param>
/// <param name="Entries">The entries that the walk read: its root and each name that it listed. Each evaluation that expands the
/// pattern is charged them.</param>
internal sealed record WildcardMatches(
    IReadOnlyList<string> Files,
    bool Capped,
    bool TooComplex = false,
    int Links = 0,
    string? StopReason = null,
    int Entries = 0)
{
    private readonly Lazy<IReadOnlyList<string>> importOrder = new(() => [.. Files.Order(StringComparer.OrdinalIgnoreCase)]);

    /// <summary>
    /// Gets the matched files in the order that MSBuild imports them: case-insensitive ordinal order of the full path, which
    /// MSBuild's own result for a wildcard import. The item lists keep <see cref="Files"/>.
    /// </summary>
    public IReadOnlyList<string> ImportOrder => importOrder.Value;
}
