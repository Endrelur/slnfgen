using Shouldly;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Configuration;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Configuration;

/// <summary>
/// Checks the msbuildSdks key of the configuration file (accuracy-gaps T8, scenario 64): absent means off, the two fields are read
/// as written, a wrong type or an unknown field names its JSON path, and the key survives a round trip.
/// </summary>
public sealed class MSBuildSdksConfigTests : IDisposable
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
    public void Load_MSBuildSdksOmitted_IsNull()
    {
        SlnfGenConfig config = Load("""{ "solution": "App.sln", "filters": [ { "name": "all" } ] }""");

        config.MSBuildSdks.ShouldBeNull();
    }

    [Fact]
    public void Load_ReadTrueWithoutAFolder_KeepsTheFolderNull()
    {
        SlnfGenConfig config = Load("""{ "solution": "App.sln", "msbuildSdks": { "read": true }, "filters": [ { "name": "all" } ] }""");

        config.MSBuildSdks.ShouldBe(new MSBuildSdksOption(Read: true, PackageFolder: null));
    }

    [Fact]
    public void Load_ReadAndFolder_AreKeptAsWritten()
    {
        SlnfGenConfig config = Load(
            """{ "solution": "App.sln", "msbuildSdks": { "read": true, "packageFolder": "~/.nuget/packages" }, "filters": [ { "name": "all" } ] }""");

        config.MSBuildSdks.ShouldBe(new MSBuildSdksOption(Read: true, PackageFolder: "~/.nuget/packages"));
    }

    [Fact]
    public void Load_EmptyObject_IsOff()
    {
        SlnfGenConfig config = Load("""{ "solution": "App.sln", "msbuildSdks": { }, "filters": [ { "name": "all" } ] }""");

        config.MSBuildSdks.ShouldBe(new MSBuildSdksOption(Read: false, PackageFolder: null));
    }

    [Theory]
    [InlineData("""{ "solution": "App.sln", "msbuildSdks": true, "filters": [ { "name": "all" } ] }""", "$.msbuildSdks")]
    [InlineData("""{ "solution": "App.sln", "msbuildSdks": { "read": "yes" }, "filters": [ { "name": "all" } ] }""", "$.msbuildSdks.read")]
    [InlineData("""{ "solution": "App.sln", "msbuildSdks": { "packageFolder": 3 }, "filters": [ { "name": "all" } ] }""", "$.msbuildSdks.packageFolder")]
    [InlineData("""{ "solution": "App.sln", "msbuildSdks": { "folder": "x" }, "filters": [ { "name": "all" } ] }""", "folder")]
    public void Load_WrongShape_IsAConfigErrorNamingTheJsonPath(string json, string path)
    {
        string configPath = Write(json);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain(path);
    }

    [Fact]
    public void Load_EmptyPackageFolder_IsAConfigError()
    {
        string configPath = Write(
            """{ "solution": "App.sln", "msbuildSdks": { "read": true, "packageFolder": " " }, "filters": [ { "name": "all" } ] }""");

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("$.msbuildSdks.packageFolder");
    }

    [Fact]
    public void Document_RoundTripsTheOption()
    {
        SlnfGenConfig config = Load(
            """{ "solution": "App.sln", "msbuildSdks": { "read": true, "packageFolder": "pkgs" }, "filters": [ { "name": "all" } ] }""");

        ConfigDocument document = ConfigDocumentFactory.From(config, schemaReference: null);

        document.MSBuildSdks.ShouldNotBeNull();
        document.MSBuildSdks.Read.ShouldBe(expected: true);
        document.MSBuildSdks.PackageFolder.ShouldBe("pkgs");
    }

    private SlnfGenConfig Load(string json)
    {
        return ResultAssertions.ValueOf(new JsonConfigLoader().Load(Write(json)));
    }

    private string Write(string json)
    {
        string path = Path.Combine(directory.FullPath, "slnfgen.json");
        File.WriteAllText(path, json);
        return path;
    }
}
