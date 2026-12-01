using Shouldly;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Configuration;
using SlnfGen.Infrastructure.Tests.Support;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Configuration;

/// <summary>
/// Checks that a null where the format expects a value is a configuration error with its JSON path, never an internal
/// error. A null is valid JSON, so the parser accepts it and the rules have to catch it.
/// </summary>
public sealed class ConfigNullEntryTests : IDisposable
{
    private readonly TempDirectory directory = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        directory.Dispose();
    }

    [Theory]
    [InlineData("{ \"solution\": \"App.sln\", \"filters\": null }", "$.filters")]
    [InlineData("{ \"solution\": \"App.sln\", \"filters\": [null] }", "$.filters[0]")]
    [InlineData("{ \"solution\": \"App.sln\", \"filters\": [ { \"name\": \"a\" }, null ] }", "$.filters[1]")]
    [InlineData(
        "{ \"solution\": \"App.sln\", \"filters\": [ { \"name\": \"a\", \"include\": [null] } ] }",
        "$.filters[0].include[0]")]
    [InlineData(
        "{ \"solution\": \"App.sln\", \"filters\": [ { \"name\": \"a\", \"exclude\": [null] } ] }",
        "$.filters[0].exclude[0]")]
    [InlineData(
        "{ \"solution\": \"App.sln\", \"properties\": { \"RepoRoot\": null }, \"filters\": [ { \"name\": \"a\" } ] }",
        "$.properties.RepoRoot")]
    public void Load_NullWhereAValueIsExpected_FailsWithConfigInvalidAndThePath(string json, string jsonPath)
    {
        string configPath = directory.WriteText("slnfgen.json", json);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain(jsonPath);
    }

    [Fact]
    public void Load_NullIncludeEntryInANamedFilter_NamesTheFilter()
    {
        string configPath = directory.WriteText(
            "slnfgen.json",
            "{ \"solution\": \"App.sln\", \"filters\": [ { \"name\": \"backend\", \"include\": [null] } ] }");

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Message.ShouldContain("backend");
    }

    [Fact]
    public void Load_PropertiesDifferingOnlyInCase_FailsWithConfigInvalid()
    {
        string configPath = directory.WriteText(
            "slnfgen.json",
            "{ \"solution\": \"App.sln\", \"properties\": { \"RepoRoot\": \".\", \"reporoot\": \"..\" }, \"filters\": [ { \"name\": \"a\" } ] }");

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("RepoRoot");
    }
}
