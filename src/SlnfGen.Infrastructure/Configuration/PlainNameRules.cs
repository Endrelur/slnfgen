using System.Globalization;
using System.Text;

namespace SlnfGen.Infrastructure.Configuration;

/// <summary>
/// Holds the character rules that a filter name and an output file name share, and the Windows device names that a file
/// name may not take. Both the name and the file name are checked against this one definition.
/// </summary>
internal static class PlainNameRules
{
    private const char Colon = ':';
    private const char Dot = '.';
    private const char Space = ' ';

    // Windows reads each of these as a device whatever the extension is, so a file with one of these base names writes
    // to the device instead of to a file.
    private static readonly HashSet<string> DeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>
    /// Finds the first character that a name may not contain: a colon, a control character or a Unicode format
    /// character, which can reorder the text on screen, as a right-to-left override does.
    /// </summary>
    /// <param name="text">The name or file name to check.</param>
    /// <returns>A short description of the forbidden character, or null when every character is allowed.</returns>
    public static string? ForbiddenCharacterIn(string text)
    {
        foreach (Rune rune in text.EnumerateRunes())
        {
            if (rune.Value == Colon)
            {
                return "a colon";
            }

            if (Rune.IsControl(rune))
            {
                return "a control character";
            }

            if (Rune.GetUnicodeCategory(rune) == UnicodeCategory.Format)
            {
                return "a Unicode format character";
            }
        }

        return null;
    }

    /// <summary>
    /// Tells whether the base name of a file is a Windows device name. The base name is the part before the first dot,
    /// without the spaces that Windows ignores around it, so <c>CON .slnf</c> and <c>nul.backup.slnf</c> both count.
    /// </summary>
    /// <param name="fileName">The file name, with its extension.</param>
    /// <returns>True when the file name would be read as a device.</returns>
    public static bool IsWindowsDeviceFileName(string fileName)
    {
        int firstDot = fileName.IndexOf(Dot, StringComparison.Ordinal);
        string stem = firstDot < 0 ? fileName : fileName[..firstDot];
        return DeviceNames.Contains(stem.Trim(Space));
    }
}
