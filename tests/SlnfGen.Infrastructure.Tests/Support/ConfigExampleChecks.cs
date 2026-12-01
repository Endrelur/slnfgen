using SlnfGen.Contracts.Configuration;
using SlnfGen.Infrastructure.Configuration;
using SlnfGen.TestSupport;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Runs the two checks that every documented configuration example must pass: the real config loader accepts it, and the
/// schema declares every property it uses.
/// </summary>
internal static class ConfigExampleChecks
{
    // The loader accepts comments and trailing commas, so the example is read the same way.
    private static readonly JsonDocumentOptions JsoncOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>
    /// Loads an example with the real config loader, from a temporary file, and counts the filters it holds.
    /// </summary>
    /// <param name="json">The JSON text of the example.</param>
    /// <returns>The number of filters. The test fails when the loader rejects the example.</returns>
    public static int LoadFilterCount(string json)
    {
        using TempDirectory directory = new();
        string configPath = directory.WriteText("example.json", json);

        SlnfGenConfig config = ResultAssertions.ValueOf(new JsonConfigLoader().Load(configPath));
        return config.Filters.Count;
    }

    /// <summary>
    /// Lists the paths of the properties in an example that the generated schema does not declare.
    /// </summary>
    /// <param name="json">The JSON text of the example.</param>
    /// <returns>The paths of the undeclared properties. Empty when the example uses only declared properties.</returns>
    public static List<string> UndeclaredPaths(string json)
    {
        JsonObject schema = JsonNode.Parse(new ConfigSchema().GetSchemaJson())!.AsObject();
        JsonNode example = JsonNode.Parse(json, documentOptions: JsoncOptions)!;

        List<string> unknownPaths = [];
        SchemaWalker.CollectUndeclaredProperties(example, schema, schema, "$", unknownPaths);
        return unknownPaths;
    }
}
