namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// What an import leads to when its path can be decided from the file alone.
/// </summary>
internal enum StaticImportKind
{
    /// <summary>
    /// The path reads a property that is not of the importing file, so it is decided for each project.
    /// </summary>
    Dynamic,

    /// <summary>
    /// The path is empty, so nothing is imported.
    /// </summary>
    Nothing,

    /// <summary>
    /// The path cannot be decided: a function or a wildcard that the evaluator does not follow.
    /// </summary>
    Undecided,

    /// <summary>
    /// The path names one file.
    /// </summary>
    File,
}
