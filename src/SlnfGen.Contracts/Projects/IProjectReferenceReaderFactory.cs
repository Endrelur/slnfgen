namespace SlnfGen.Contracts.Projects;

/// <summary>
/// Creates the project reader for one run. A reader keeps the imported files it has read, so a run creates one reader and
/// uses it for every project, and each file is read once per run.
/// </summary>
public interface IProjectReferenceReaderFactory
{
    /// <summary>
    /// Creates a reader with an empty cache of imported files.
    /// </summary>
    /// <returns>A new reader for one run.</returns>
    IProjectReferenceReader Create();
}
