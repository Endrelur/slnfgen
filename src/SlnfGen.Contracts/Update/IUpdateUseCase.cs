using SlnfGen.Domain.Results;

namespace SlnfGen.Contracts.Update;

/// <summary>
/// Replaces the running slnfgen executable with a release, or reports whether a release is newer.
/// </summary>
public interface IUpdateUseCase
{
    /// <summary>
    /// Resolves the release to compare with, compares it with the running version, and installs it when the request asks for
    /// an install and the release differs.
    /// </summary>
    /// <param name="request">The running version, the requested version and whether the run only checks.</param>
    /// <param name="cancellationToken">Stops the run when the user cancels it.</param>
    /// <returns>The report, or a failure that names why the update did not finish. A failure changes nothing on disk.</returns>
    Result<UpdateReport> Execute(UpdateRequest request, CancellationToken cancellationToken);
}
