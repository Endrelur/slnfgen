namespace SlnfGen.Infrastructure.ErrorMapping;

/// <summary>
/// How much a failure may say about the file it names. Project and solution files give the full detail. An imported file
/// inside the solution gives its specific reason, but a broken XML file gives only its line and position. An imported file
/// outside the solution gives only the generic phrase, because the answers about it reveal what the disk holds.
/// </summary>
internal enum FailureDisclosure
{
    /// <summary>
    /// The file is a project or solution file, and every detail is reported.
    /// </summary>
    Full,

    /// <summary>
    /// The file is an imported file inside the solution. Its XML error names no element or text of the file.
    /// </summary>
    ImportedInside,

    /// <summary>
    /// The file is an imported file outside the solution. Its failures give the generic phrase and the path only.
    /// </summary>
    ImportedOutside,
}
