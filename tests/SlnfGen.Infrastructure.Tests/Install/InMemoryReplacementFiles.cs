using SlnfGen.Infrastructure.Install;

namespace SlnfGen.Infrastructure.Tests.Install;

/// <summary>
/// Stands in for the file system of the replacer, so that a test runs the Windows rename-aside steps and simulates a locked
/// file: a move from or a delete of a locked path fails with the error that Windows raises for a file in use.
/// </summary>
internal sealed class InMemoryReplacementFiles : IReplacementFiles
{
    private readonly Dictionary<string, string> contents = new(StringComparer.Ordinal);
    private readonly HashSet<string> lockedForMove = new(StringComparer.Ordinal);
    private readonly HashSet<string> lockedForDelete = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets the moves that were made, in order, as source and destination pairs.
    /// </summary>
    public List<(string Source, string Destination)> Moves { get; } = [];

    /// <summary>
    /// Gets the paths that were deleted, in order.
    /// </summary>
    public List<string> Deletes { get; } = [];

    /// <summary>
    /// Gets every move and delete in the order it was made, so that a test can check the sequence of the steps.
    /// </summary>
    public List<string> Operations { get; } = [];

    /// <summary>
    /// Gets whether the permissions were copied at least once.
    /// </summary>
    public bool PermissionsCopied
    {
        get;
        private set;
    }

    /// <summary>
    /// Creates a file with the given content.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <param name="content">The content.</param>
    public void Put(string path, string content)
    {
        contents[path] = content;
    }

    /// <summary>
    /// Gets the content of a file, or null when it does not exist.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>The content.</returns>
    public string? Get(string path)
    {
        return contents.TryGetValue(path, out string? content) ? content : null;
    }

    /// <summary>
    /// Makes a path fail when it is moved, as if another process held the file open.
    /// </summary>
    /// <param name="path">The path to lock.</param>
    public void LockForMove(string path)
    {
        lockedForMove.Add(path);
    }

    /// <summary>
    /// Makes a path fail when it is deleted.
    /// </summary>
    /// <param name="path">The path to lock.</param>
    public void LockForDelete(string path)
    {
        lockedForDelete.Add(path);
    }

    /// <inheritdoc/>
    public bool Exists(string path)
    {
        return contents.ContainsKey(path);
    }

    /// <inheritdoc/>
    public void Move(string source, string destination)
    {
        if (lockedForMove.Contains(source))
        {
            throw new IOException($"The process cannot access the file '{source}' because it is being used by another process.");
        }

        if (!contents.TryGetValue(source, out string? content))
        {
            throw new FileNotFoundException("The source is missing.", source);
        }

        Moves.Add((source, destination));
        Operations.Add($"move {source} -> {destination}");
        contents[destination] = content;
        contents.Remove(source);
    }

    /// <inheritdoc/>
    public void Delete(string path)
    {
        if (lockedForDelete.Contains(path))
        {
            throw new IOException($"The file '{path}' is in use.");
        }

        Deletes.Add(path);
        Operations.Add($"delete {path}");
        contents.Remove(path);
    }

    /// <inheritdoc/>
    public void CopyPermissions(string source, string destination)
    {
        PermissionsCopied = true;
    }
}
