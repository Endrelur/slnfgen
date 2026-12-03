using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using SlnfGen.Infrastructure.Files;
using System.Text.Json;

namespace SlnfGen.Infrastructure.Projects.Sdks;

/// <summary>
/// Reads the msbuild-sdks object of a global.json: the SDKs that the repository pins, each to a version.
/// </summary>
internal static class GlobalJsonPins
{
    private const string PinsProperty = "msbuild-sdks";
    private const int MaxDepth = 64;

    /// <summary>
    /// Gets the pins of no file.
    /// </summary>
    public static IReadOnlyDictionary<string, string> None { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Reads the pins of a global.json, through the bounded reader. A file that cannot be read or parsed pins nothing, as for a
    /// repository without one.
    /// </summary>
    /// <param name="fullPath">The full path of the global.json, or null when there is none.</param>
    /// <returns>The version of each pinned SDK, by name without case.</returns>
    public static IReadOnlyDictionary<string, string> Read(string? fullPath)
    {
        if (fullPath is null)
        {
            return None;
        }

        BoundaryFailure failure = new(ErrorCode.ProjectUnreadable, fullPath, "global.json");
        Result<IReadOnlyDictionary<string, string>> read = BoundedFileReader.Read(
            fullPath,
            FileSizeLimits.ConfigAndFilterBytes,
            failure,
            Parse);
        return read.TryGetValue(out IReadOnlyDictionary<string, string>? pins) ? pins : None;
    }

    private static IReadOnlyDictionary<string, string> Parse(Stream stream)
    {
        var options = new JsonDocumentOptions
        {
            AllowTrailingCommas = true,
            CommentHandling = JsonCommentHandling.Skip,
            MaxDepth = MaxDepth,
        };
        using var document = JsonDocument.Parse(stream, options);
        if (document.RootElement.ValueKind != JsonValueKind.Object
            || !document.RootElement.TryGetProperty(PinsProperty, out JsonElement pins)
            || pins.ValueKind != JsonValueKind.Object)
        {
            return None;
        }

        Dictionary<string, string> versions = new(StringComparer.OrdinalIgnoreCase);
        foreach (JsonProperty pin in pins.EnumerateObject())
        {
            if (pin.Value.ValueKind == JsonValueKind.String && pin.Value.GetString() is { Length: > 0 } version)
            {
                versions[pin.Name] = version;
            }
        }

        return versions;
    }
}
