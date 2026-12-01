using SlnfGen.Domain.Projects;
using System.Text;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Replaces <c>$(Name)</c> in reference text with its value. The built-in directory properties are computed from the
/// project file. A user value is substituted as written: the application has already turned any path it contains into an
/// absolute folder, so this class does not interpret it.
/// </summary>
internal sealed class MSBuildPropertyExpander(
    ProjectPath projectDirectory,
    IReadOnlyDictionary<string, string> userProperties)
{
    private const string ThisFileDirectoryName = "MSBuildThisFileDirectory";
    private const string ProjectDirectoryName = "MSBuildProjectDirectory";
    private const string ReferenceStart = "$(";
    private const char ReferenceEnd = ')';

    /// <summary>
    /// Replaces every property reference in a text.
    /// </summary>
    /// <param name="text">The reference text that may contain property references.</param>
    /// <returns>The expanded text, or the failure that names the property that is not defined, or the failure that the
    /// text is too long. The text is never built past the limit.</returns>
    public ExpansionOutcome Expand(string text)
    {
        StringBuilder expanded = new(Math.Min(text.Length, ReferenceText.MaxFollowedLength));
        int position = 0;
        while (position < text.Length)
        {
            int referenceStart = text.IndexOf(ReferenceStart, position, StringComparison.Ordinal);
            int literalEnd = referenceStart < 0 ? text.Length : referenceStart;
            if (!TryAppend(expanded, text.AsSpan(position, literalEnd - position)))
            {
                return TooLong();
            }

            if (referenceStart < 0)
            {
                break;
            }

            ExpansionOutcome replacement = ReplacementAt(text, referenceStart, out int referenceEnd);
            if (replacement.Text is null)
            {
                return replacement;
            }

            if (!TryAppend(expanded, replacement.Text))
            {
                return TooLong();
            }

            position = referenceEnd + 1;
        }

        return ExpansionOutcome.Expanded(expanded.ToString());
    }

    /// <summary>
    /// Appends a piece only when the result stays within the limit. The check comes first, so an over-long piece is never
    /// copied into the builder.
    /// </summary>
    private static bool TryAppend(StringBuilder expanded, ReadOnlySpan<char> piece)
    {
        if (expanded.Length + piece.Length > ReferenceText.MaxFollowedLength)
        {
            return false;
        }

        expanded.Append(piece);
        return true;
    }

    private static ExpansionOutcome TooLong()
    {
        return ExpansionOutcome.Failed(
            UnresolvedReferenceKind.TooLong,
            $"the reference is longer than {ReferenceText.MaxFollowedLength} characters after property expansion");
    }

    private ExpansionOutcome ReplacementAt(string text, int referenceStart, out int referenceEnd)
    {
        referenceEnd = text.IndexOf(ReferenceEnd, referenceStart);
        if (referenceEnd < 0)
        {
            return Undefined("property reference is not closed with ')'");
        }

        string name = text[(referenceStart + ReferenceStart.Length)..referenceEnd];
        return ValueOf(name);
    }

    private ExpansionOutcome ValueOf(string name)
    {
        if (string.Equals(name, ThisFileDirectoryName, StringComparison.OrdinalIgnoreCase))
        {
            return ExpansionOutcome.Expanded(projectDirectory.Value + PathSeparators.Forward);
        }

        if (string.Equals(name, ProjectDirectoryName, StringComparison.OrdinalIgnoreCase))
        {
            return ExpansionOutcome.Expanded(projectDirectory.Value);
        }

        if (userProperties.TryGetValue(name, out string? userValue))
        {
            return ExpansionOutcome.Expanded(userValue);
        }

        return Undefined($"property '{ReferenceText.Shorten(name)}' is not defined");
    }

    private static ExpansionOutcome Undefined(string reason)
    {
        return ExpansionOutcome.Failed(UnresolvedReferenceKind.UndefinedProperty, reason);
    }
}
