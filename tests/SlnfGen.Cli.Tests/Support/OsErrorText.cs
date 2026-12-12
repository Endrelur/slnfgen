using System.Text;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Replaces the operating system's wording for a file that cannot be read. That wording is the platform's, not the tool's:
/// 'No such file or directory' on Linux and macOS, 'Could not find a part of the path' on Windows. The rest of the message is
/// the tool's and is compared as it is.
/// </summary>
internal static class OsErrorText
{
    /// <summary>
    /// The text that stands for the operating system's wording in the expected output.
    /// </summary>
    public const string Placeholder = "{OS-ERROR}";

    private const string Start = "could not be accessed: ";
    private const string End = ". The references in that file";

    /// <summary>
    /// Replaces the wording between 'could not be accessed: ' and '. The references in that file' with the placeholder.
    /// </summary>
    /// <param name="text">A message, a line of text output or a JSON string.</param>
    /// <returns>The text with the wording replaced.</returns>
    public static string Normalise(string text)
    {
        var builder = new StringBuilder(text.Length);
        int position = 0;
        while (true)
        {
            int start = text.IndexOf(Start, position, StringComparison.Ordinal);
            if (start < 0)
            {
                break;
            }

            int wording = start + Start.Length;
            int end = text.IndexOf(End, wording, StringComparison.Ordinal);
            if (end < 0)
            {
                break;
            }

            builder.Append(text, position, wording - position).Append(Placeholder);
            position = end;
        }

        return builder.Append(text, position, text.Length - position).ToString();
    }
}
