using System.Text.Json;

namespace SlnfGen.Infrastructure.ErrorMapping;

/// <summary>
/// Turns a JSON parse failure into the words a user needs: the JSON path of the value that broke the format and what the
/// format expected there. System.Text.Json names .NET types in its message, which a user cannot act on, so the message is
/// replaced when the exception points at a member. A failure at the root keeps the library message, which carries the
/// line and column of a syntax error.
/// </summary>
internal static class JsonFailureDetail
{
    private const string RootPath = "$";
    private const string UnmappedMemberMarker = "could not be mapped to any .NET member";
    private const string ConversionMarker = "could not be converted to ";
    private const string DuplicateMarker = "Duplicate property '";
    private const string PathSuffixMarker = " Path: ";

    /// <summary>
    /// Describes a JSON failure as the text that follows "does not match the expected format".
    /// </summary>
    /// <param name="exception">The failure that System.Text.Json raised.</param>
    /// <returns>The JSON path and the expectation when the failure is on a member, otherwise the exception's own message.</returns>
    public static string Of(JsonException exception)
    {
        if (string.IsNullOrEmpty(exception.Path) || string.Equals(exception.Path, RootPath, StringComparison.Ordinal))
        {
            return $": {exception.Message}";
        }

        return $" at {exception.Path}: {ExpectationOf(exception)}";
    }

    private static string ExpectationOf(JsonException exception)
    {
        string message = exception.Message;
        if (message.Contains(UnmappedMemberMarker, StringComparison.Ordinal))
        {
            return $"the property '{LastSegmentOf(exception.Path!)}' is not part of the format.";
        }

        if (message.Contains(ConversionMarker, StringComparison.Ordinal))
        {
            return "the value does not have the expected type.";
        }

        if (message.Contains(DuplicateMarker, StringComparison.Ordinal))
        {
            return $"the property '{LastSegmentOf(exception.Path!)}' appears more than once in the same object.";
        }

        return WithoutPathSuffix(message);
    }

    private static string LastSegmentOf(string jsonPath)
    {
        int lastDot = jsonPath.LastIndexOf('.');
        return lastDot < 0 ? jsonPath : jsonPath[(lastDot + 1)..];
    }

    private static string WithoutPathSuffix(string message)
    {
        int suffixStart = message.IndexOf(PathSuffixMarker, StringComparison.Ordinal);
        return suffixStart < 0 ? message : message[..suffixStart];
    }
}
