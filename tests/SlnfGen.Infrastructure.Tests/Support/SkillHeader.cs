using Shouldly;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Reads the header of an agent skill file: the block of `key: value` lines between two lines of three dashes.
/// </summary>
internal static class SkillHeader
{
    private const string Fence = "---";

    /// <summary>
    /// Reads the header of a skill file.
    /// </summary>
    /// <param name="lines">The lines of the file.</param>
    /// <returns>The value of each key in the header.</returns>
    public static Dictionary<string, string> Parse(string[] lines)
    {
        lines.ShouldNotBeEmpty();
        bool startsWithFence = string.Equals(lines[0], Fence, StringComparison.Ordinal);
        startsWithFence.ShouldBeTrue(customMessage: "The file must start with a line of three dashes.");

        Dictionary<string, string> header = new(StringComparer.Ordinal);
        for (int index = 1; index < lines.Length; index++)
        {
            if (string.Equals(lines[index], Fence, StringComparison.Ordinal))
            {
                break;
            }

            AddField(header, lines[index]);
        }

        return header;
    }

    private static void AddField(Dictionary<string, string> header, string line)
    {
        int separator = line.IndexOf(':', StringComparison.Ordinal);
        if (separator <= 0)
        {
            return;
        }

        string key = line[..separator].Trim();
        string value = line[(separator + 1)..].Trim();
        header[key] = value;
    }
}
