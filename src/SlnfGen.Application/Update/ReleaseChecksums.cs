using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Update;

/// <summary>
/// Reads the SHA256SUMS file of a release, which lists one digest and one file name per line in the format of sha256sum.
/// </summary>
internal static class ReleaseChecksums
{
    private const int DigestLength = 64;
    private const int SeparatorLength = 2;
    private const string TextModeSeparator = "  ";
    private const string BinaryModeSeparator = " *";

    /// <summary>
    /// Reads every line of a checksum file.
    /// </summary>
    /// <param name="text">The text of the file.</param>
    /// <returns>The entries in file order, or an <see cref="ErrorCode.UpdateFeedInvalid"/> failure that names the first bad line.</returns>
    public static Result<IReadOnlyList<ChecksumEntry>> Parse(string text)
    {
        List<ChecksumEntry> entries = [];
        string[] lines = text.Split('\n');
        for (int index = 0; index < lines.Length; index++)
        {
            string line = lines[index].TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            if (!TryParseLine(line, out ChecksumEntry? entry))
            {
                return Result.Failure<IReadOnlyList<ChecksumEntry>>(UpdateErrors.FeedInvalid(
                    $"SHA256SUMS line {index + 1} is not in the sha256sum format: a digest, two spaces and a file name."));
            }

            entries.Add(entry);
        }

        if (entries.Count == 0)
        {
            return Result.Failure<IReadOnlyList<ChecksumEntry>>(UpdateErrors.FeedInvalid("SHA256SUMS lists no files."));
        }

        if (entries.Select(entry => entry.FileName).Distinct(StringComparer.Ordinal).Count() != entries.Count)
        {
            return Result.Failure<IReadOnlyList<ChecksumEntry>>(UpdateErrors.FeedInvalid("SHA256SUMS lists a file twice."));
        }

        return Result.Success<IReadOnlyList<ChecksumEntry>>(entries);
    }

    private static bool TryParseLine(string line, [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out ChecksumEntry entry)
    {
        entry = null;
        if (line.Length <= DigestLength + SeparatorLength)
        {
            return false;
        }

        string digest = line[..DigestLength];
        string separator = line.Substring(DigestLength, SeparatorLength);
        string fileName = line[(DigestLength + SeparatorLength)..];
        if (!IsHex(digest) || !IsSeparator(separator) || !IsPlainFileName(fileName))
        {
            return false;
        }

        entry = new ChecksumEntry(FileName: fileName, Sha256Hex: digest);
        return true;
    }

    private static bool IsSeparator(string separator)
    {
        return separator is TextModeSeparator or BinaryModeSeparator;
    }

    private static bool IsHex(string digest)
    {
        return digest.All(char.IsAsciiHexDigit);
    }

    // A release file name never holds a folder, so a name with a separator is refused before anything uses it.
    private static bool IsPlainFileName(string fileName)
    {
        return fileName.Length > 0 && fileName.IndexOfAny(['/', '\\']) < 0;
    }
}
