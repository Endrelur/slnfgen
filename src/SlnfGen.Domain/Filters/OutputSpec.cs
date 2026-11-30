namespace SlnfGen.Domain.Filters;

/// <summary>
/// Where a filter file is written. Missing parts fall back to defaults chosen by the configuration loader.
/// </summary>
/// <param name="Directory">The folder for the filter file, or null for the default folder.</param>
/// <param name="FileName">The file name, or null to derive it from the filter name.</param>
public sealed record OutputSpec(string? Directory, string? FileName);
