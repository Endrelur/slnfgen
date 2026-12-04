namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Reads the name of an unsupported function from the reason that the evaluator gives for it, so that the evidence can name it.
/// The two reason texts are the ones that the condition, template and function passes write.
/// </summary>
internal static class UnsupportedFunctionName
{
    private const string FunctionPrefix = "the function '";
    private const string NotSupportedSuffix = "' is not supported";
    private const string NotASupportedFunction = "' is not a supported function";

    /// <summary>
    /// Gets the name of the function that a reason says is not supported.
    /// </summary>
    /// <param name="reason">The reason text, which may be empty.</param>
    /// <returns>The function name, such as MSBuild::Unsupported, or null when the reason names no unsupported function.</returns>
    public static string? Of(string reason)
    {
        int prefix = reason.IndexOf(FunctionPrefix, StringComparison.Ordinal);
        if (prefix >= 0)
        {
            int start = prefix + FunctionPrefix.Length;
            int end = reason.IndexOf('\'', start);
            if (end > start && string.CompareOrdinal(reason, end, NotSupportedSuffix, 0, NotSupportedSuffix.Length) == 0)
            {
                return reason[start..end];
            }
        }

        int closing = reason.IndexOf(NotASupportedFunction, StringComparison.Ordinal);
        if (closing > 0)
        {
            int opening = reason.LastIndexOf('\'', closing - 1);
            if (opening >= 0 && opening < closing)
            {
                return reason[(opening + 1)..closing];
            }
        }

        return null;
    }
}
