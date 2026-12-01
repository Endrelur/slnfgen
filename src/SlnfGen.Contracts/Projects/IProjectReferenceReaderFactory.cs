namespace SlnfGen.Contracts.Projects;

/// <summary>
/// Creates the project reader for one run. A reader keeps the imported files it has read, so a run creates one reader and
/// uses it for every project, and each file is read once per run.
/// </summary>
public interface IProjectReferenceReaderFactory
{
    /// <summary>
    /// Creates a reader with an empty cache of imported files, for a run whose configuration says whether imported files
    /// are followed.
    /// </summary>
    /// <param name="followImports">True to evaluate the imported files and follow the references they hold. False to read
    /// only the project files and report the references in imported files.</param>
    /// <returns>A new reader for one run.</returns>
    IProjectReferenceReader Create(bool followImports);
}
