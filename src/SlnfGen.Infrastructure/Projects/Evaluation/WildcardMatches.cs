namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The files that one wildcard matched on disk, in ordinal order, and whether the match stopped at the limit.
/// </summary>
/// <param name="Files">The full paths of the matched files, sorted. Empty when the match was capped.</param>
/// <param name="Capped">True when more files matched than the limit, so the pattern adds no file.</param>
internal sealed record WildcardMatches(IReadOnlyList<string> Files, bool Capped);
