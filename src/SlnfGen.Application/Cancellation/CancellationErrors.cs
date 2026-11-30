using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Cancellation;

/// <summary>
/// Creates the failure that use cases return when the user cancelled a run before it finished.
/// </summary>
internal static class CancellationErrors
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
