namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// What an import leads to when its path reads nothing but the importing file's own reserved properties.
/// </summary>
/// <param name="Kind">Whether the import is decided per project, imports nothing, cannot be decided, or names a file.</param>
/// <param name="FullPath">The full path of the imported file when the kind is File, otherwise null.</param>
internal sealed record StaticImport(StaticImportKind Kind, string? FullPath)
{
    /// <summary>
    /// Gets the outcome of an import whose path is decided for each project.
    /// </summary>
    public static StaticImport Dynamic { get; } = new(StaticImportKind.Dynamic, FullPath: null);
}
