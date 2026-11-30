namespace SlnfGen.Infrastructure.ErrorMapping;

/// <summary>
/// Describes what an adapter was doing with a file when an exception escaped, so that the error names the file and the
/// kind of failure.
/// </summary>
/// <param name="Code">The category of the failure to report.</param>
/// <param name="Path">The file or folder the operation works on.</param>
/// <param name="Description">What the file is, such as "Config file", used at the start of the message.</param>
internal sealed record BoundaryFailure(Domain.Results.ErrorCode Code, string Path, string Description);
