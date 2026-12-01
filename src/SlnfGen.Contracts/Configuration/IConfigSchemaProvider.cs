namespace SlnfGen.Contracts.Configuration;

/// <summary>
/// Supplies the JSON Schema of the configuration file, so that editors and the committed schema file share one source.
/// </summary>
public interface IConfigSchemaProvider
{
    /// <summary>
    /// Gets the JSON Schema of the configuration file format.
    /// </summary>
    /// <returns>The schema as indented JSON text that ends with a line feed.</returns>
    string GetSchemaJson();
}
