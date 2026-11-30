using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Generate;

/// <summary>
/// Creates the failures that the generate pipeline returns for conditions that are not tied to one file.
/// </summary>
internal static class GenerationErrors
{
    /// <summary>
    /// Creates the failure returned when the user cancelled the run.
    /// </summary>
    /// <returns>An unexpected failure with the message "Cancelled".</returns>
    public static Error Cancelled()
    {
        return new Error(Code: ErrorCode.Unexpected, Message: "Cancelled", Path: null);
    }
}
