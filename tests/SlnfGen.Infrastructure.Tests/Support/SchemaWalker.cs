using System.Text.Json.Nodes;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Walks a JSON Schema and a JSON instance together, checking that objects declare the properties they use. It is a
/// key-level check, because the BCL has no JSON Schema validator and the tests must not add one.
/// </summary>
internal static class SchemaWalker
{
    private const string PointerPrefix = "#/";

    /// <summary>
    /// Lists every object schema that declares properties but does not forbid extra ones.
    /// </summary>
    /// <param name="schema">The schema node to search.</param>
    /// <param name="path">The location of the node, used to name each offender.</param>
    /// <returns>The locations of the offending schema nodes.</returns>
    public static List<string> ObjectsAllowingExtras(JsonObject schema, string path)
    {
        List<string> offenders = [];
        if (schema["properties"] is JsonObject declared)
        {
            if (!IsFalse(schema["additionalProperties"]))
            {
                offenders.Add(path);
            }

            foreach (KeyValuePair<string, JsonNode?> property in declared)
            {
                offenders.AddRange(ObjectsAllowingExtras(property.Value!.AsObject(), $"{path}/properties/{property.Key}"));
            }
        }

        if (schema["items"] is JsonObject items)
        {
            offenders.AddRange(ObjectsAllowingExtras(items, $"{path}/items"));
        }

        return offenders;
    }

    /// <summary>
    /// Finds every property of an instance that the schema does not declare, following references.
    /// </summary>
    /// <param name="instance">The JSON value to check.</param>
    /// <param name="schemaNode">The schema that describes the value.</param>
    /// <param name="rootSchema">The schema document, used to resolve references.</param>
    /// <param name="path">The JSON path of the value, used to name each unknown property.</param>
    /// <param name="unknownPaths">Receives the JSON path of each unknown property.</param>
    public static void CollectUndeclaredProperties(
        JsonNode instance,
        JsonNode schemaNode,
        JsonObject rootSchema,
        string path,
        List<string> unknownPaths)
    {
        JsonObject schema = ResolveReference(schemaNode.AsObject(), rootSchema);
        if (instance is JsonArray instanceItems)
        {
            for (int index = 0; index < instanceItems.Count; index++)
            {
                CollectUndeclaredProperties(instanceItems[index]!, schema["items"]!, rootSchema, $"{path}[{index}]", unknownPaths);
            }

            return;
        }

        if (instance is JsonObject instanceObject)
        {
            CollectFromObject(instanceObject, schema, rootSchema, path, unknownPaths);
        }
    }

    private static void CollectFromObject(
        JsonObject instanceObject,
        JsonObject schema,
        JsonObject rootSchema,
        string path,
        List<string> unknownPaths)
    {
        JsonObject declared = schema["properties"] as JsonObject ?? [];
        JsonNode? extraSchema = schema["additionalProperties"];
        foreach (KeyValuePair<string, JsonNode?> property in instanceObject)
        {
            string propertyPath = $"{path}.{property.Key}";
            if (declared.TryGetPropertyValue(property.Key, out JsonNode? propertySchema) && propertySchema is not null)
            {
                CollectUndeclaredProperties(property.Value!, propertySchema, rootSchema, propertyPath, unknownPaths);
            }
            else if (extraSchema is JsonObject valueSchema)
            {
                CollectUndeclaredProperties(property.Value!, valueSchema, rootSchema, propertyPath, unknownPaths);
            }
            else if (declared.Count > 0 || IsFalse(extraSchema))
            {
                unknownPaths.Add(propertyPath);
            }
        }
    }

    private static JsonObject ResolveReference(JsonObject schema, JsonObject rootSchema)
    {
        if (!schema.TryGetPropertyValue("$ref", out JsonNode? reference) || reference is null)
        {
            return schema;
        }

        string pointer = reference.GetValue<string>().Replace(PointerPrefix, string.Empty, StringComparison.Ordinal);
        JsonNode target = rootSchema;
        foreach (string segment in pointer.Split('/'))
        {
            target = target is JsonArray items
                ? items[int.Parse(segment, System.Globalization.CultureInfo.InvariantCulture)]!
                : target[segment]!;
        }

        return target.AsObject();
    }

    private static bool IsFalse(JsonNode? keyword)
    {
        return keyword is JsonValue value && value.TryGetValue(out bool flag) && !flag;
    }
}
