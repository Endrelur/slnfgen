using SlnfGen.Domain.Results;
using SlnfGen.Domain.Versions;

namespace SlnfGen.Cli.Composition;

/// <summary>
/// Reads the version of the running build. The version text that <c>--version</c> prints comes from here, and so does the
/// version that <c>update</c> compares with, so the two never disagree.
/// </summary>
internal static class ApplicationVersion
{
    /// <summary>
    /// Gets the version text of the build, such as <c>0.1.0</c>, or <c>unknown</c> when the assembly has no version.
    /// </summary>
    public static string Text
    {
        get
        {
            Version? assemblyVersion = typeof(ApplicationVersion).Assembly.GetName().Version;
            return assemblyVersion?.ToString(3) ?? "unknown";
        }
    }

    /// <summary>
    /// Reads the version of the build as a semantic version.
    /// </summary>
    /// <returns>The version, or an <see cref="ErrorCode.Unexpected"/> failure when the build has no readable version.</returns>
    public static Result<SemanticVersion> Current()
    {
        Result<SemanticVersion> parsed = SemanticVersion.Parse(Text);
        if (parsed.IsSuccess)
        {
            return parsed;
        }

        return Result.Failure<SemanticVersion>(new Error(
            Code: ErrorCode.Unexpected,
            Message: $"The version of this build is not known ('{Text}'). Reinstall slnfgen.",
            Path: null));
    }
}
