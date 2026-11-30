namespace SlnfGen.Domain.Results;

/// <summary>
/// Describes why an operation failed, in a form that can be shown to a user and tested by code.
/// </summary>
/// <param name="Code">The category of the failure.</param>
/// <param name="Message">A sentence that explains the failure to a person.</param>
/// <param name="Path">The file or folder the failure is about, when one applies.</param>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1716")]
public readonly record struct Error(ErrorCode Code, string Message, string? Path = null);
