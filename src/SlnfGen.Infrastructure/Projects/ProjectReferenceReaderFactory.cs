using SlnfGen.Contracts.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Creates the project reader for a run, each with its own index of the imported files it has read.
/// </summary>
internal sealed class ProjectReferenceReaderFactory : IProjectReferenceReaderFactory
{
    /// <summary>
    /// Creates a reader with an empty index of imported files.
    /// </summary>
    /// <param name="followImports">Whether the imported files are followed.</param>
    /// <returns>A new reader for one run.</returns>
    public IProjectReferenceReader Create(bool followImports)
    {
        return new ProjectReferenceReader(new ImportIndex(), new EvaluationRun(), followImports);
    }
}
