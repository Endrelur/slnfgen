using Shouldly;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Infrastructure.Configuration;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Configuration;

/// <summary>
/// Checks the exact bytes that the config writer produces for the configuration shapes that init and the tests use.
/// </summary>
public sealed class JsonConfigWriterTests : IDisposable
{
    private readonly TempDirectory directory = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public void Write_WithSchemaReference_WritesSchemaPropertyFirst()
    {
        string configPath = directory.PathOf("slnfgen.json");

        ResultAssertions.ShouldSucceed(new JsonConfigWriter().Write(configPath, Rich(), includeSchemaReference: true));

        File.ReadAllText(configPath).ShouldStartWith(
            "{\n  \"$schema\": \"" + ConfigFixtures.SchemaReference + "\",\n  \"solution\": ");
    }

    [Fact]
    public void Write_WithoutSchemaReference_OmitsSchemaProperty()
    {
        string configPath = directory.PathOf("slnfgen.json");

        ResultAssertions.ShouldSucceed(new JsonConfigWriter().Write(configPath, Rich(), includeSchemaReference: false));

        File.ReadAllText(configPath).ShouldNotContain("$schema");
    }

    [Fact]
    public void Write_MinimalConfig_WritesTheExpectedBytes()
    {
        string configPath = directory.PathOf("slnfgen.json");

        ResultAssertions.ShouldSucceed(new JsonConfigWriter().Write(
            configPath,
            ConfigFixtures.Minimal(directory.FullPath),
            includeSchemaReference: true));

        File.ReadAllText(configPath).ShouldBe(
            "{\n"
            + "  \"$schema\": \"" + ConfigFixtures.SchemaReference + "\",\n"
            + "  \"solution\": \"App.slnx\",\n"
            + "  \"properties\": {},\n"
            + "  \"filters\": [\n"
            + "    {\n"
            + "      \"name\": \"default\",\n"
            + "      \"include\": [],\n"
            + "      \"exclude\": [\n"
            + "        {\n"
            + "          \"project\": \"**/*Tests*\",\n"
            + "          \"withDependencies\": false\n"
            + "        }\n"
            + "      ]\n"
            + "    }\n"
            + "  ]\n"
            + "}\n");
    }

    [Fact]
    public void Write_Output_IsUtf8WithoutByteOrderMarkAndLfWithOneFinalNewline()
    {
        string configPath = directory.PathOf("slnfgen.json");

        ResultAssertions.ShouldSucceed(new JsonConfigWriter().Write(configPath, Rich(), includeSchemaReference: true));

        byte[] bytes = File.ReadAllBytes(configPath);
        bool hasByteOrderMark = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        hasByteOrderMark.ShouldBeFalse();
        bytes.ShouldNotContain((byte)'\r');
        bytes[^1].ShouldBe((byte)'\n');
        bytes[^2].ShouldNotBe((byte)'\n');
    }

    [Fact]
    public void Write_MissingDirectory_CreatesTheDirectory()
    {
        string configPath = directory.PathOf(Path.Combine("nested", "config", "slnfgen.json"));

        ResultAssertions.ShouldSucceed(new JsonConfigWriter().Write(configPath, Rich(), includeSchemaReference: false));

        File.Exists(configPath).ShouldBeTrue();
    }

    private SlnfGenConfig Rich()
    {
        return ConfigFixtures.Rich(directory.FullPath);
    }
}
