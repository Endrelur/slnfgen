using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;

namespace SlnfGen.Infrastructure.Projects.Sdks;

/// <summary>
/// Checks that an SDK's name and version, which the repository chooses, are a plain NuGet package id and an exact version, and
/// turns them into the folder names that NuGet uses in its package folder. Anything else is refused, so that neither can name a
/// path outside the folder.
/// </summary>
internal static class NuGetNames
{
    private const int MaxIdLength = 100;
    private const int MaxVersionLength = 128;
    private const int MaxNumbers = 4;
    private const int PaddedNumbers = 3;
    private const char Dot = '.';
    private const char ReleaseSeparator = '-';
    private const char MetadataSeparator = '+';

    /// <summary>
    /// Tells whether a name is a plain NuGet package id: letters, digits and underscores in words joined by single dots or hyphens, at
    /// most 100 characters.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>True for a plain id.</returns>
    public static bool IsPlainId(string name)
    {
        if (name.Length == 0 || name.Length > MaxIdLength)
        {
            return false;
        }

        bool afterSeparator = true;
        foreach (char character in name)
        {
            if (IsWordCharacter(character))
            {
                afterSeparator = false;
            }
            else if ((character == Dot || character == ReleaseSeparator) && !afterSeparator)
            {
                afterSeparator = true;
            }
            else
            {
                return false;
            }
        }

        return !afterSeparator;
    }

    /// <summary>
    /// Gets the folder of a package id: the id in lower case, as NuGet writes it.
    /// </summary>
    /// <param name="id">A plain id.</param>
    /// <returns>The folder name.</returns>
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "NuGet writes package folders in lower case.")]
    public static string FolderOfId(string id)
    {
        return id.ToLowerInvariant();
    }

    /// <summary>
    /// Turns an exact version into the folder that NuGet writes it to: two to four numbers padded to three, a fourth number dropped
    /// when it is zero, the release label kept, the build metadata dropped, in lower case. A range, a wildcard or any other text is
    /// refused.
    /// </summary>
    /// <param name="version">The version text.</param>
    /// <param name="folder">The folder name, when the text is an exact version.</param>
    /// <returns>True for an exact version.</returns>
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "NuGet writes version folders in lower case.")]
    public static bool TryVersionFolder(string version, [NotNullWhen(true)] out string? folder)
    {
        folder = null;
        if (version.Length == 0 || version.Length > MaxVersionLength)
        {
            return false;
        }

        if (!TrySplit(version, out string? numbers, out string? label) || !TryNumbers(numbers, out List<int>? parts))
        {
            return false;
        }

        StringBuilder text = new();
        text.AppendJoin(Dot, parts.Select(part => part.ToString(CultureInfo.InvariantCulture)));
        if (label is not null)
        {
            text.Append(ReleaseSeparator).Append(label);
        }

        folder = text.ToString().ToLowerInvariant();
        return true;
    }

    /// <summary>
    /// Makes a name safe to show in a message: control characters become '?', and a long name is cut.
    /// </summary>
    /// <param name="name">The name as the repository wrote it.</param>
    /// <returns>The text to show.</returns>
    public static string Shown(string name)
    {
        string cut = name.Length > MaxIdLength ? name[..MaxIdLength] + "..." : name;
        return string.Create(cut.Length, cut, static (span, source) =>
        {
            for (int index = 0; index < source.Length; index++)
            {
                span[index] = char.IsControl(source[index]) ? '?' : source[index];
            }
        });
    }

    /// <summary>
    /// Splits a version into its numbers and its release label, and checks the label and the build metadata, which is dropped.
    /// </summary>
    private static bool TrySplit(string version, [NotNullWhen(true)] out string? numbers, out string? label)
    {
        numbers = null;
        label = null;
        int metadata = version.IndexOf(MetadataSeparator, StringComparison.Ordinal);
        string withoutMetadata = metadata < 0 ? version : version[..metadata];
        if (metadata >= 0 && !IsLabel(version[(metadata + 1)..]))
        {
            return false;
        }

        int release = withoutMetadata.IndexOf(ReleaseSeparator, StringComparison.Ordinal);
        label = release < 0 ? null : withoutMetadata[(release + 1)..];
        if (label is not null && !IsLabel(label))
        {
            return false;
        }

        numbers = release < 0 ? withoutMetadata : withoutMetadata[..release];
        return true;
    }

    private static bool TryNumbers(string text, [NotNullWhen(true)] out List<int>? parts)
    {
        parts = null;
        string[] pieces = text.Split(Dot);
        if (pieces.Length > MaxNumbers)
        {
            return false;
        }

        List<int> numbers = [];
        foreach (string piece in pieces)
        {
            if (piece.Length == 0 || !piece.All(char.IsAsciiDigit)
                || !int.TryParse(piece, NumberStyles.None, CultureInfo.InvariantCulture, out int number))
            {
                return false;
            }

            numbers.Add(number);
        }

        while (numbers.Count < PaddedNumbers)
        {
            numbers.Add(0);
        }

        if (numbers.Count == MaxNumbers && numbers[^1] == 0)
        {
            numbers.RemoveAt(numbers.Count - 1);
        }

        parts = numbers;
        return true;
    }

    private static bool IsLabel(string text)
    {
        if (text.Length == 0)
        {
            return false;
        }

        foreach (string piece in text.Split(Dot))
        {
            if (piece.Length == 0 || !piece.All(character => char.IsAsciiLetterOrDigit(character) || character == ReleaseSeparator))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsWordCharacter(char character)
    {
        return char.IsAsciiLetterOrDigit(character) || character == '_';
    }
}
