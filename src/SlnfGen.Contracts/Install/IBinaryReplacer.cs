using SlnfGen.Domain.Results;

namespace SlnfGen.Contracts.Install;

/// <summary>
/// Puts a verified new executable in place of the installed one. On any failure the installed executable stays as it was.
/// </summary>
public interface IBinaryReplacer
{
    /// <summary>
    /// Replaces the executable. The replacement file must be in the same folder as the target, so that the move is one step
    /// on the file system.
    /// </summary>
    /// <param name="targetPath">The installed executable.</param>
    /// <param name="replacementPath">The verified new executable, in the same folder.</param>
    /// <returns>Success, or an <see cref="Domain.Results.ErrorCode.UpdateReplaceFailed"/> failure. The replacement file is removed on failure.</returns>
    Result Replace(string targetPath, string replacementPath);
}
