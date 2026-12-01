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
    /// <returns>A failure with the code <see cref="ErrorCode.Cancelled"/> and the message "Cancelled".</returns>
    public static Error Cancelled()
    {
        return new Error(Code: ErrorCode.Cancelled, Message: "Cancelled", Path: null);
    }
}
