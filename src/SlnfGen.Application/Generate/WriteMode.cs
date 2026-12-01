namespace SlnfGen.Application.Generate;

/// <summary>
/// Says whether a generate run writes filter files. The run computes it once from the request, so no stage reads the
/// request flags itself.
/// </summary>
internal enum WriteMode
{
    /// <summary>
    /// Filter files that differ from disk are written.
    /// </summary>
    Write,

    /// <summary>
    /// Filter files are compared with disk but never written, which is the case for a dry run and for a check.
    /// </summary>
    Preview,
}
