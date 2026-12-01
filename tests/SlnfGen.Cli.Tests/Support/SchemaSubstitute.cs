using NSubstitute;
using SlnfGen.Contracts.Configuration;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Stands in for the schema provider, which returns a fixed schema text for the schema command to write.
/// </summary>
internal sealed class SchemaSubstitute
{
    /// <summary>
    /// Creates the substitute, which returns a small schema text until a test says otherwise.
    /// </summary>
    public SchemaSubstitute()
    {
        Instance = Substitute.For<IConfigSchemaProvider>();
        Instance.GetSchemaJson().Returns("{ \"type\": \"object\" }\n");
    }

    /// <summary>
    /// Gets the substitute that the container registers.
    /// </summary>
    public IConfigSchemaProvider Instance
    {
        get;
    }

    /// <summary>
    /// Makes the schema provider return the text for every call.
    /// </summary>
    /// <param name="schemaJson">The schema text to return.</param>
    public void Returns(string schemaJson)
    {
        Instance.GetSchemaJson().Returns(schemaJson);
    }
}
