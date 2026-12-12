using Shouldly;
using SlnfGen.Infrastructure.Configuration;
using SlnfGen.Infrastructure.Tests.Support;
using System.Text.Json.Nodes;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Configuration;

/// <summary>
/// Checks the structure of the generated configuration schema, because the BCL has no JSON Schema validator. The
/// checks are key-level: they confirm that objects reject unknown properties and that the example configuration uses
/// only declared properties.
/// </summary>
public sealed class ConfigSchemaContentTests
{
    private const string ExampleConfig = """
        {
          "$schema": "https://raw.githubusercontent.com/Endrelur/slnfgen/main/schema/slnfgen.schema.json",
          "solution": "src/MyApp.slnx",
          "properties": { "RepoRoot": "." },
          "filters": [
            {
              "name": "backend",
              "output": { "directory": "filters", "fileName": "backend.slnf" },
              "include": [
                { "project": "MyApp.Api", "withDependencies": true },
                { "project": "src/Shared/**", "withDependencies": false }
              ],
              "exclude": [
                { "project": "**/*.Tests", "withDependencies": false }
              ]
            }
          ]
        }
        """;

    [Fact]
    public void Schema_Root_RequiresFilters()
    {
        JsonObject schema = ParseGeneratedSchema();

        JsonArray required = schema["required"]!.AsArray();

        required.Select(name => name!.GetValue<string>()).ShouldContain("filters", StringComparer.Ordinal);
    }

    [Fact]
    public void Schema_EveryObjectWithDeclaredProperties_RejectsUnknownProperties()
    {
        JsonObject schema = ParseGeneratedSchema();

        SchemaWalker.ObjectsAllowingExtras(schema, "#").ShouldBeEmpty();
    }

    [Fact]
    public void Schema_DeclaresTheSchemaReferenceProperty()
    {
        JsonObject schema = ParseGeneratedSchema();

        schema["properties"]!.AsObject().ContainsKey("$schema").ShouldBeTrue();
    }

    [Fact]
    public void Schema_ExampleConfig_UsesOnlyDeclaredProperties()
    {
        JsonObject schema = ParseGeneratedSchema();
        JsonNode example = JsonNode.Parse(ExampleConfig)!;

        List<string> unknownPaths = [];
        SchemaWalker.CollectUndeclaredProperties(example, schema, schema, "$", unknownPaths);

        unknownPaths.ShouldBeEmpty();
    }

    [Fact]
    public void Schema_ConfigWithUnknownProperty_IsReportedWithItsPath()
    {
        JsonObject schema = ParseGeneratedSchema();
        JsonNode config = JsonNode.Parse("""
            { "solution": "App.sln", "filters": [ { "name": "all", "colour": "red" } ] }
            """)!;

        List<string> unknownPaths = [];
        SchemaWalker.CollectUndeclaredProperties(config, schema, schema, "$", unknownPaths);

        unknownPaths.ShouldBe(["$.filters[0].colour"]);
    }

    [Fact]
    public void Schema_FollowImports_IsABooleanProperty()
    {
        JsonObject schema = ParseGeneratedSchema();

        JsonNode? followImports = schema["properties"]!["followImports"];

        followImports.ShouldNotBeNull();
        followImports!["type"]!.ToJsonString().ShouldContain("boolean");
    }

    private static JsonObject ParseGeneratedSchema()
    {
        return JsonNode.Parse(new ConfigSchema().GetSchemaJson())!.AsObject();
    }
}
