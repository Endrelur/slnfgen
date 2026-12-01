using SlnfGen.Domain.Results;

namespace SlnfGen.Contracts.Projects;

/// <summary>
/// Reads the project references of one project file.
/// </summary>
public interface IProjectReferenceReader
{
    /// <summary>
    /// Reads the references of the project described by a request.
    /// </summary>
    /// <param name="request">The project to read and the properties needed to resolve its references.</param>
    /// <returns>The references, or a failure when the project file cannot be read or parsed.</returns>
    Result<ProjectReferences> Read(ProjectReadRequest request);
}
