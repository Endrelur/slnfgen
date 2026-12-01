using Spectre.Console;

namespace SlnfGen.Cli.Rendering.Text;

/// <summary>
/// Formats values that several text reports show the same way, so that the wording and number format are defined once.
/// </summary>
internal static class TextFormatting
{
    private const char ReplacementCharacter = '?';

    /// <summary>
    /// Formats a duration in seconds with two decimal places, with the invariant culture so that output does not change
    /// with the machine's locale.
    /// </summary>
    /// <param name="elapsed">The duration to format.</param>
    /// <returns>The duration, such as <c>1.42 s</c>.</returns>
    public static string Elapsed(TimeSpan elapsed)
    {
        return FormattableString.Invariant($"{elapsed.TotalSeconds:0.00} s");
    }

    /// <summary>
    /// Makes a value that came from the user, a file or a message safe to print as terminal markup. Control characters
    /// other than tab and newline, including escape, bell and delete, are replaced with a question mark, so that a file name
    /// cannot move the cursor, clear the screen or set a title. Markup brackets are escaped so they print as written.
    /// </summary>
    /// <param name="text">The text to print.</param>
    /// <returns>The text with control characters replaced and markup escaped.</returns>
    public static string Escape(string text)
    {
        return Markup.Escape(HasControlCharacter(text) ? ReplaceControlCharacters(text) : text);
    }

    private static bool HasControlCharacter(string text)
    {
        foreach (char character in text)
        {
            if (IsReplaceable(character))
            {
                return true;
            }
        }

        return false;
    }

    private static string ReplaceControlCharacters(string text)
    {
        char[] characters = text.ToCharArray();
        for (int index = 0; index < characters.Length; index++)
        {
            if (IsReplaceable(characters[index]))
            {
                characters[index] = ReplacementCharacter;
            }
        }

        return new string(characters);
    }

    private static bool IsReplaceable(char character)
    {
        return char.IsControl(character) && character is not ('\t' or '\n');
    }
}
