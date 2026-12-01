namespace SlnfGen.Infrastructure.Install;

/// <summary>
/// The file operations that the binary replacer needs. The system implementation calls the file system; a test implementation
/// simulates a file that another process holds open.
/// </summary>
internal interface IReplacementFiles
{
    /// <summary>
    /// Checks whether a file exists.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <returns>True when the file exists.</returns>
    bool Exists(string path);

    /// <summary>
    /// Moves a file to a new path, replacing a file that already has that path.
    /// </summary>
    /// <param name="source">The file to move.</param>
    /// <param name="destination">The new path.</param>
    void Move(string source, string destination);

    /// <summary>
    /// Deletes a file.
    /// </summary>
    /// <param name="path">The file.</param>
    void Delete(string path);

    /// <summary>
    /// Gives the destination the permissions of the source, with the owner's execute bit set.
    /// </summary>
    /// <param name="source">The file whose permissions are copied.</param>
    /// <param name="destination">The file that receives them.</param>
    void CopyPermissions(string source, string destination);
}
