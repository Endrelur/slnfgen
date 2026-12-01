using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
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
    /// <returns>The text with every reference replaced, or a failure whose message names the property that is not defined.</returns>
    public Result<string> Expand(string text)
    {
        StringBuilder expanded = new(text.Length);
        int position = 0;
        while (position < text.Length)
        {
            int referenceStart = text.IndexOf(ReferenceStart, position, StringComparison.Ordinal);
            if (referenceStart < 0)
            {
                expanded.Append(text, position, text.Length - position);
                break;
            }

            expanded.Append(text, position, referenceStart - position);
            Result<string> replacement = ReplacementAt(text, referenceStart, out int referenceEnd);
            if (!replacement.TryGetValue(out string? replacementText))
            {
                return replacement;
            }

            expanded.Append(replacementText);
            position = referenceEnd + 1;
        }

        return Result.Success(expanded.ToString());
    }

    private Result<string> ReplacementAt(string text, int referenceStart, out int referenceEnd)
    {
        referenceEnd = text.IndexOf(ReferenceEnd, referenceStart);
        if (referenceEnd < 0)
        {
            return Failure("property reference is not closed with ')'");
        }

        string name = text[(referenceStart + ReferenceStart.Length)..referenceEnd];
        return ValueOf(name);
    }

    private Result<string> ValueOf(string name)
    {
        if (string.Equals(name, ThisFileDirectoryName, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Success(projectDirectory.Value + "/");
        }

        if (string.Equals(name, ProjectDirectoryName, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Success(projectDirectory.Value);
        }

        if (userProperties.TryGetValue(name, out string? userValue))
        {
            return Result.Success(userValue);
        }

        return Failure($"property '{name}' is not defined");
    }

    private static Result<string> Failure(string reason)
    {
        return Result.Failure<string>(new Error(ErrorCode.ProjectUnreadable, reason));
    }
}
