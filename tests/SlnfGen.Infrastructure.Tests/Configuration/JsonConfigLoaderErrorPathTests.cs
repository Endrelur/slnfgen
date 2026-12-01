using Shouldly;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Configuration;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Configuration;

/// <summary>
/// Checks that a configuration error names the JSON path of the value that broke the format, so the user can find it.
/// </summary>
public sealed class JsonConfigLoaderErrorPathTests : IDisposable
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
    public void Load_UnknownTopLevelProperty_NamesTheJsonPath()
    {
        string configPath = WriteConfig("""
            { "colour": "red", "solution": "App.sln", "filters": [ { "name": "all" } ] }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("at $.colour:");
    }

    [Fact]
    public void Load_UnknownPropertyInSecondFilter_NamesTheJsonPathWithTheIndex()
    {
        string configPath = WriteConfig("""
            { "solution": "App.sln", "filters": [
                { "name": "backend" },
                { "name": "front", "colour": "red" }
              ] }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("at $.filters[1].colour:");
    }

    [Fact]
    public void Load_WrongTypeForWithDependencies_NamesTheJsonPathAndThatTheTypeIsWrong()
    {
        string configPath = WriteConfig("""
            { "solution": "App.sln", "filters": [
                { "name": "backend", "include": [ { "project": "App", "withDependencies": "yes" } ] }
              ] }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("at $.filters[0].include[0].withDependencies:");
        error.Message.ShouldContain("the value does not have the expected type.");
    }

    [Fact]
    public void Load_UnknownPropertyMessage_DoesNotNameTheDotNetType()
    {
        string configPath = WriteConfig("""
            { "solution": "App.sln", "filters": [ { "name": "all", "colour": "red" } ] }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Message.ShouldNotContain("ConfigFilterDocument");
        error.Message.ShouldContain("the property 'colour' is not part of the format");
    }

    [Fact]
    public void Load_DuplicateTopLevelKey_FailsNamingTheJsonPathAndTheKey()
    {
        string configPath = WriteConfig("""
            { "solution": "App.sln", "filters": [ { "name": "a" } ],
              "filters": [ { "name": "b" } ] }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("at $.filters:");
        error.Message.ShouldContain("the property 'filters' appears more than once");
        error.Message.ShouldNotContain("ConfigDocument");
    }

    [Fact]
    public void Load_DuplicateNestedKey_FailsNamingTheJsonPathAndTheKey()
    {
        string configPath = WriteConfig("""
            { "solution": "App.sln", "filters": [ { "name": "backend", "name": "front" } ] }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("at $.filters[0].name:");
        error.Message.ShouldContain("the property 'name' appears more than once");
        error.Message.ShouldNotContain("ConfigFilterDocument");
    }

    private string WriteConfig(string json)
    {
        return directory.WriteText("slnfgen.json", json);
    }
}
