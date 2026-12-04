using Shouldly;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Configuration;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Configuration;

/// <summary>
/// Checks the operatingSystems key of the configuration file (spec scenarios 24): an absent key evaluates all three systems,
/// a named list is read in its order without repeats and without case, and a wrong name or an empty list names its JSON path.
/// </summary>
public sealed class OperatingSystemsConfigTests : IDisposable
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
    public void Load_OperatingSystemsOmitted_IsNull_AndAllThreeAreEvaluated()
    {
        string configPath = WriteConfig("""
            { "solution": "App.sln", "filters": [ { "name": "all" } ] }
            """);

        SlnfGenConfig config = ResultAssertions.ValueOf(new JsonConfigLoader().Load(configPath));

        config.OperatingSystems.ShouldBeNull();
    }

    [Fact]
    public void Load_OperatingSystemsNamed_IsReadInOrder_WithoutRepeatsAndWithoutCase()
    {
        string configPath = WriteConfig("""
            { "solution": "App.sln", "operatingSystems": [ "Linux", "windows", "linux" ], "filters": [ { "name": "all" } ] }
            """);

        SlnfGenConfig config = ResultAssertions.ValueOf(new JsonConfigLoader().Load(configPath));

        config.OperatingSystems.ShouldBe(["linux", "windows"]);
    }

    [Fact]
    public void Load_OperatingSystemsWithAWrongName_NamesTheJsonPathOfThatName()
    {
        string configPath = WriteConfig("""
            { "solution": "App.sln", "operatingSystems": [ "linux", "mac" ], "filters": [ { "name": "all" } ] }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("at $.operatingSystems[1]: 'mac' is not an operating system");
    }

    [Fact]
    public void Load_OperatingSystemsEmpty_IsAnError()
    {
        string configPath = WriteConfig("""
            { "solution": "App.sln", "operatingSystems": [], "filters": [ { "name": "all" } ] }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("names no operating system");
    }

    [Fact]
    public void Load_OperatingSystemsOfWrongType_NamesTheJsonPath()
    {
        string configPath = WriteConfig("""
            { "solution": "App.sln", "operatingSystems": "linux", "filters": [ { "name": "all" } ] }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("at $.operatingSystems");
    }

    [Theory]
    [InlineData("[ null ]", 0)]
    [InlineData("[ \"linux\", null ]", 1)]
    public void Load_OperatingSystemsWithANull_IsAConfigErrorThatNamesTheJsonPath(string list, int index)
    {
        string configPath = WriteConfig($$"""
            { "solution": "App.sln", "operatingSystems": {{list}}, "filters": [ { "name": "all" } ] }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain($"at $.operatingSystems[{index}]");
    }

    private string WriteConfig(string json)
    {
        string path = Path.Combine(directory.FullPath, "slnfgen.json");
        File.WriteAllText(path, json);
        return path;
    }
}
