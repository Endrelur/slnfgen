using SlnfGen.Contracts.Install;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;

namespace SlnfGen.Infrastructure.Install;

/// <summary>
/// Puts a verified executable in place of the installed one. On POSIX systems one rename replaces the file while the old one
/// keeps running. On Windows the running file is renamed aside, the new file is moved in, and the old file is removed when
/// possible. Any failure restores the original, and the replacement file is always removed on failure.
/// </summary>
internal sealed class FileBinaryReplacer(IReplacementFiles files, IPlatformFacts platform) : IBinaryReplacer
{
    private const string ExecutableDescription = "Executable";
    private const string OldSuffix = ".old";
    private const string FolderMismatchMessage =
        "The new executable is not in the folder of the installed one, so it cannot be moved into place. Nothing was changed.";

    /// <summary>
    /// Replaces the installed executable with the new one.
    /// </summary>
    /// <param name="targetPath">The installed executable.</param>
    /// <param name="replacementPath">The verified new executable, in the same folder.</param>
    /// <returns>Success, or an <see cref="ErrorCode.UpdateReplaceFailed"/> failure with the original kept in place.</returns>
    public Result Replace(string targetPath, string replacementPath)
    {
        Result replaced = IsSameFolder(targetPath, replacementPath)
            ? ReplaceInFolder(targetPath, replacementPath)
            : Result.Failure(new Error(Code: ErrorCode.UpdateReplaceFailed, Message: FolderMismatchMessage, Path: targetPath));
        if (replaced.IsFailure)
        {
            DeleteQuietly(replacementPath);
        }

        return replaced;
    }

    private Result ReplaceInFolder(string targetPath, string replacementPath)
    {
        return platform.IsWindows
            ? RenameAsideThenMove(targetPath, replacementPath)
            : MoveOver(targetPath, replacementPath);
    }

    private Result MoveOver(string targetPath, string replacementPath)
    {
        return Guard(targetPath, () =>
        {
            files.CopyPermissions(targetPath, replacementPath);
            files.Move(replacementPath, targetPath);
        });
    }

    private Result RenameAsideThenMove(string targetPath, string replacementPath)
    {
        string asidePath = targetPath + OldSuffix;

        // A file left by an earlier update is removed first, so that the rename below has a free name.
        if (files.Exists(asidePath))
        {
            DeleteQuietly(asidePath);
        }

        Result renamed = Guard(targetPath, () => files.Move(targetPath, asidePath));
        if (renamed.IsFailure)
        {
            return renamed;
        }

        Result placed = Guard(targetPath, () => files.Move(replacementPath, targetPath));
        if (placed.IsFailure)
        {
            return RestoreOriginal(asidePath, targetPath, placed);
        }

        // The old file cannot be removed while the old process still runs on Windows. The next update removes it.
        DeleteQuietly(asidePath);
        return Result.Success();
    }

    private Result RestoreOriginal(string asidePath, string targetPath, Result placementFailure)
    {
        Result restored = Guard(targetPath, () => files.Move(asidePath, targetPath));
        if (restored.IsSuccess)
        {
            return placementFailure;
        }

        return Result.Failure(new Error(
            Code: ErrorCode.UpdateReplaceFailed,
            Message: $"The new executable could not be moved in, and the original could not be put back. It is at '{asidePath}'.",
            Path: targetPath));
    }

    private static bool IsSameFolder(string targetPath, string replacementPath)
    {
        return string.Equals(Path.GetDirectoryName(targetPath), Path.GetDirectoryName(replacementPath), StringComparison.Ordinal);
    }

    private static Result Guard(string path, Action operation)
    {
        var failure = new BoundaryFailure(ErrorCode.UpdateReplaceFailed, path, ExecutableDescription);
        return BoundaryGuard.RunAction(failure, operation);
    }

    private void DeleteQuietly(string path)
    {
        // A failed cleanup does not change the outcome: the caller already reports whether the replacement worked.
        _ = Guard(path, () =>
        {
            if (files.Exists(path))
            {
                files.Delete(path);
            }
        });
    }
}
