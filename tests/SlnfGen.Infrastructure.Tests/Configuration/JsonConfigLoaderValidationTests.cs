using Shouldly;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Configuration;
using SlnfGen.Infrastructure.Tests.Support;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Configuration;

/// <summary>
/// Checks that the config loader rejects a configuration that breaks a rule, with a message that names the problem.
/// </summary>
public sealed class JsonConfigLoaderValidationTests : IDisposable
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
    public void Load_UnknownProperty_FailsNamingTheProperty()
    {
        string configPath = WriteConfig("""
            { "solution": "App.sln", "colour": "red", "filters": [ { "name": "all" } ] }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("colour");
    }

    [Fact]
    public void Load_UnknownPropertyInFilter_FailsNamingTheProperty()
    {
        string configPath = WriteConfig("""
            { "solution": "App.sln", "filters": [ { "name": "all", "outptu": {} } ] }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("outptu");
    }

    [Fact]
    public void Load_NoTopLevelSolutionAndFilterWithoutSolution_FailsNamingTheFilter()
    {
        string configPath = WriteConfig("""
            { "filters": [ { "name": "backend" } ] }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("backend");
    }

    [Fact]
    public void Load_BlankTopLevelSolutionAndFilterWithBlankSolution_FailsNamingTheFilter()
    {
        string configPath = WriteConfig("""
            { "solution": "  ", "filters": [ { "name": "backend", "solution": "" } ] }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("backend");
    }

    [Fact]
    public void Load_NoTopLevelSolutionButEveryFilterHasOne_Loads()
    {
        string configPath = WriteConfig("""
            { "filters": [
                { "name": "backend", "solution": "Back.slnx" },
                { "name": "front", "solution": "Front.sln" }
              ] }
            """);

        SlnfGenConfig config = ResultAssertions.ValueOf(new JsonConfigLoader().Load(configPath));

        config.Solution.ShouldBe(string.Empty);
        config.Filters.Count.ShouldBe(2);
    }

    [Fact]
    public void Load_NoFilters_FailsNamingFilters()
    {
        string configPath = WriteConfig("""
            { "solution": "App.sln", "filters": [] }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("filters");
    }

    [Fact]
    public void Load_FiltersMissing_FailsNamingFilters()
    {
        string configPath = WriteConfig("""
            { "solution": "App.sln" }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("filters");
    }

    [Theory]
    [InlineData("\"\"")]
    [InlineData("\"   \"")]
    [InlineData("null")]
    public void Load_BlankOrMissingFilterName_FailsWithConfigInvalid(string nameJson)
    {
        string configPath = WriteConfig($$"""
            { "solution": "App.sln", "filters": [ { "name": {{nameJson}} } ] }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
    }

    [Fact]
    public void Load_DuplicateFilterNamesIgnoringCase_FailsNamingTheName()
    {
        string configPath = WriteConfig("""
            { "solution": "App.sln", "filters": [ { "name": "Backend" }, { "name": "backend" } ] }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("backend");
    }

    [Theory]
    [InlineData("sub/backend.slnf")]
    [InlineData("sub\\\\backend.slnf")]
    public void Load_FileNameWithPathSeparator_FailsNamingTheFilter(string fileName)
    {
        string configPath = WriteConfig($$"""
            { "solution": "App.sln", "filters": [ { "name": "backend", "output": { "fileName": "{{fileName}}" } } ] }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("backend");
    }

    [Theory]
    [InlineData("backend.sln")]
    [InlineData("backend.txt")]
    [InlineData("backend")]
    public void Load_FileNameWithoutSlnfExtension_Fails(string fileName)
    {
        string configPath = WriteConfig($$"""
            { "solution": "App.sln", "filters": [ { "name": "backend", "output": { "fileName": "{{fileName}}" } } ] }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("backend");
    }

    [Fact]
    public void Load_FileNameWithUpperCaseSlnfExtension_Loads()
    {
        string configPath = WriteConfig("""
            { "solution": "App.sln", "filters": [ { "name": "backend", "output": { "fileName": "Back.SLNF" } } ] }
            """);

        SlnfGenConfig config = ResultAssertions.ValueOf(new JsonConfigLoader().Load(configPath));

        config.Filters[0].Output.FileName.ShouldBe("Back.SLNF");
    }

    [Fact]
    public void Load_IncludeWithBlankProject_FailsNamingTheFilter()
    {
        string configPath = WriteConfig("""
            { "solution": "App.sln", "filters": [ { "name": "backend", "include": [ { "project": " " } ] } ] }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("backend");
    }

    [Fact]
    public void Load_ExcludeWithBlankProject_FailsNamingTheFilter()
    {
        string configPath = WriteConfig("""
            { "solution": "App.sln", "filters": [ { "name": "backend", "exclude": [ { "project": "" } ] } ] }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("backend");
    }

    [Fact]
    public void Load_RuleWithoutProject_FailsWithConfigInvalid()
    {
        string configPath = WriteConfig("""
            { "solution": "App.sln", "filters": [ { "name": "backend", "include": [ { "withDependencies": true } ] } ] }
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
    }

    [Fact]
    public void Load_InvalidJson_FailsWithConfigInvalidAndTheLocation()
    {
        string configPath = WriteConfig("""
            { "solution": "App.sln", "filters": [ { "name": "backend" } ]
            """);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Path.ShouldBe(configPath);
        error.Message.ShouldContain("line");
    }

    [Fact]
    public void Load_EmptyFile_FailsWithConfigInvalid()
    {
        string configPath = WriteConfig(string.Empty);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
    }

    [Fact]
    public void Load_RootIsNotAnObject_FailsWithConfigInvalid()
    {
        string configPath = WriteConfig("[1, 2, 3]");

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
    }

    private string WriteConfig(string json)
    {
        return directory.WriteText("slnfgen.json", json);
    }
}
