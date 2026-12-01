using System.ComponentModel;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;

namespace SlnfGen.Infrastructure.Configuration;

/// <summary>
/// Copies the <see cref="DescriptionAttribute"/> of each configuration member into the schema node that describes it,
/// so that editors show the same text as the source.
/// </summary>
internal static class SchemaDescriptions
{
    /// <summary>
    /// Adds a description to a schema node when its member or type has one.
    /// </summary>
    /// <param name="context">The member or type that the schema node describes.</param>
    /// <param name="schema">The schema node generated for it.</param>
    /// <returns>The same schema node, with a description when one exists.</returns>
    public static JsonNode AddTo(JsonSchemaExporterContext context, JsonNode schema)
    {
        string? description = DescriptionOf(context);
        if (description is not null && schema is JsonObject schemaObject)
        {
            schemaObject["description"] = description;
        }

        return schema;
    }

    private static string? DescriptionOf(JsonSchemaExporterContext context)
    {
        ICustomAttributeProvider source = context.PropertyInfo?.AttributeProvider ?? context.TypeInfo.Type;
        DescriptionAttribute? attribute = source.GetCustomAttributes(typeof(DescriptionAttribute), inherit: false)
            .OfType<DescriptionAttribute>()
            .FirstOrDefault();
        return attribute?.Description;
    }
}
