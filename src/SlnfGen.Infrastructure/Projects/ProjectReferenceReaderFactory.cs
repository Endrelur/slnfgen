using SlnfGen.Contracts.Projects;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Creates the project reader for a run, each with its own index of the imported files it has read.
/// </summary>
internal sealed class ProjectReferenceReaderFactory : IProjectReferenceReaderFactory
{
    /// <summary>
    /// Creates a reader with an empty index of imported files.
    /// </summary>
    /// <returns>A new reader for one run.</returns>
    public IProjectReferenceReader Create()
    {
        return new ProjectReferenceReader(new ImportIndex());
    }
}
