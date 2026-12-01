using SlnfGen.Contracts.Configuration;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization.Metadata;

namespace SlnfGen.Infrastructure.Configuration;

/// <summary>
/// Generates the JSON Schema of the configuration file from the same types that the loader and the writer use, so the
/// schema cannot drift from the format the tool reads.
/// </summary>
/// <remarks>
/// The schema is built from reflection metadata, because source-generated metadata does not expose the description
/// attributes that the schema needs. The naming and unmapped-member rules still come from the context's options, so
/// they are declared once.
/// </remarks>
internal sealed class ConfigSchema : IConfigSchemaProvider
{
    private const string SchemaDialect = "https://json-schema.org/draft/2020-12/schema";

    private static readonly JsonSerializerOptions SchemaWriteOptions = new()
    {
        WriteIndented = true,
        IndentSize = 2,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly JsonSerializerOptions DescriptionSourceOptions = new(ConfigJsonContext.Default.Options)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
    };

    /// <summary>
    /// Generates the schema text.
    /// </summary>
    /// <returns>The schema as indented JSON with LF line endings and a final line feed.</returns>
    public string GetSchemaJson()
    {
        JsonTypeInfo typeInfo = DescriptionSourceOptions.GetTypeInfo(typeof(ConfigDocument));
        JsonSchemaExporterOptions exporterOptions = new()
        {
            TreatNullObliviousAsNonNullable = true,
            TransformSchemaNode = SchemaDescriptions.AddTo,
        };
        JsonObject schema = JsonSchemaExporter.GetJsonSchemaAsNode(typeInfo, exporterOptions)!.AsObject();
        schema.Insert(0, "$schema", JsonValue.Create(SchemaDialect));
        return schema.ToJsonString(SchemaWriteOptions) + "\n";
    }
}
