using System.Text.Json;

namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// Reads the JSON that the tests compare against: the tool's report, the fixture pins, and the .slnf files it writes.
/// </summary>
internal static class JsonReport
{
    private static readonly JsonSerializerOptions ReadOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>
    /// Reads a JSON document into a type, and fails the test with the text when it does not parse.
    /// </summary>
    /// <typeparam name="T">The type that the document describes.</typeparam>
    /// <param name="json">The JSON text.</param>
    /// <returns>The value that the document describes.</returns>
    public static T Read<T>(string json)
    {
        T? value = JsonSerializer.Deserialize<T>(json, ReadOptions);
        return value ?? throw new InvalidDataException($"The JSON document is empty: {json}");
    }
}
