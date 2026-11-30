using Shouldly;
using SlnfGen.Infrastructure.Configuration;
using SlnfGen.Infrastructure.Tests.Support;
using System.Text;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Configuration;

/// <summary>
/// Checks that the committed configuration schema matches the schema generated from the configuration types.
/// </summary>
/// <remarks>
/// After changing a configuration type, regenerate the file with
/// <c>SLNFGEN_UPDATE_SCHEMA=1 dotnet test tests/SlnfGen.Infrastructure.Tests</c>. Without that variable the test fails
/// and prints the same command.
/// </remarks>
public sealed class ConfigSchemaFreshnessTests
{
    private const string UpdateVariable = "SLNFGEN_UPDATE_SCHEMA";
    private const string RegenerateHint =
        "schema/slnfgen.schema.json is out of date. Regenerate it with: "
        + "SLNFGEN_UPDATE_SCHEMA=1 dotnet test tests/SlnfGen.Infrastructure.Tests";

    [Fact]
    public void CommittedSchema_MatchesTheGeneratedSchema()
    {
        string schemaPath = RepositoryFiles.PathOf("schema", "slnfgen.schema.json");
        string generated = new ConfigSchema().GetSchemaJson();

        if (string.Equals(System.Environment.GetEnvironmentVariable(UpdateVariable), "1", StringComparison.Ordinal))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(schemaPath)!);
            File.WriteAllText(schemaPath, generated, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            return;
        }

        File.Exists(schemaPath).ShouldBeTrue(customMessage: RegenerateHint);
        string committed = File.ReadAllText(schemaPath).Replace("\r\n", "\n", StringComparison.Ordinal);
        committed.ShouldBe(generated, customMessage: RegenerateHint);
    }
}
