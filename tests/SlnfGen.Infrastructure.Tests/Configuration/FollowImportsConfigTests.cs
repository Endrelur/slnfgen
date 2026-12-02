using Shouldly;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Configuration;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Configuration;

/// <summary>
/// Checks the followImports switch of the configuration file: it is read as a boolean, it is true when omitted, a wrong type
/// names its JSON path, and a file written with the default (true) does not gain the key.
/// </summary>
public sealed class FollowImportsConfigTests : IDisposable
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
    public void Load_FollowImportsTrue_IsRead()
    {
        string configPath = WriteConfig("""
            { "solution": "App.sln", "followImports": true, "filters": [ { "name": "all" } ] }
            """);

        SlnfGenConfig config = ResultAssertions.ValueOf(new JsonConfigLoader().Load(configPath));

        config.FollowImports.ShouldBeTrue();
    }

    [Fact]
    public void Load_FollowImportsOmitted_IsTrue()
    {
        string configPath = WriteConfig("""
            { "solution": "App.sln", "filters": [ { "name": "all" } ] }
            """);

        SlnfGenConfig config = ResultAssertions.ValueOf(new JsonConfigLoader().Load(configPath));

        config.FollowImports.ShouldBeTrue();
    }

    [Fact]
    public void Load_FollowImportsOfWrongType_NamesTheJsonPath()
    {
        string configPath = WriteConfig("""
            { "solution": "App.sln", "followImports": "yes", "filters": [ { "name": "all" } ] }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("at $.followImports:");
    }

    [Fact]
    public void Write_FollowImportsFalse_WritesTheKeyAndLoadsBackAsFalse()
    {
        SlnfGenConfig original = ConfigFixtures.Rich(directory.FullPath);
        SlnfGenConfig config = original with
        {
            FollowImports = false,
        };
        string configPath = directory.PathOf("slnfgen.json");
        ResultAssertions.ShouldSucceed(new JsonConfigWriter().Write(configPath, config, includeSchemaReference: false));

        File.ReadAllText(configPath).ShouldContain("\"followImports\": false");
        ResultAssertions.ValueOf(new JsonConfigLoader().Load(configPath)).FollowImports.ShouldBeFalse();
    }

    [Fact]
    public void Write_FollowImportsTrue_OmitsTheKey()
    {
        SlnfGenConfig original = ConfigFixtures.Rich(directory.FullPath);
        SlnfGenConfig config = original with
        {
            FollowImports = true,
        };
        string configPath = directory.PathOf("slnfgen.json");
        ResultAssertions.ShouldSucceed(new JsonConfigWriter().Write(configPath, config, includeSchemaReference: false));

        File.ReadAllText(configPath).ShouldNotContain("followImports");
    }

    private string WriteConfig(string json)
    {
        return directory.WriteText("slnfgen.json", json);
    }
}
