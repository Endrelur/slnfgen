using Shouldly;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Configuration;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Configuration;

/// <summary>
/// Checks that no two filters of one configuration write the same output file, compared ignoring case, and that a
/// configuration whose filters write different files loads.
/// </summary>
public sealed class ConfigOutputFileTests : IDisposable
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
    public void Load_TwoFiltersWithTheSameFileName_FailsNamingBothFilters()
    {
        string configPath = WriteTwoFilters(
            first: ("alpha", "same.slnf", null),
            second: ("beta", "same.slnf", null));

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("alpha");
        error.Message.ShouldContain("beta");
        error.Message.ShouldContain("same.slnf");
    }

    [Fact]
    public void Load_TwoFileNamesDifferingOnlyInCase_FailsNamingBothFilters()
    {
        string configPath = WriteTwoFilters(
            first: ("alpha", "same.slnf", null),
            second: ("beta", "SAME.slnf", null));

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("alpha");
        error.Message.ShouldContain("beta");
    }

    [Fact]
    public void Load_DefaultFileNameCollidesWithAnotherExplicitFileName_FailsNamingBothFilters()
    {
        string configPath = WriteTwoFilters(
            first: ("Backend", null, null),
            second: ("front", "backend.SLNF", null));

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("Backend");
        error.Message.ShouldContain("front");
    }

    [Fact]
    public void Load_FolderDotAndNoFolderResolveToTheSameFile_FailsNamingBothFilters()
    {
        string configPath = WriteTwoFilters(
            first: ("alpha", "same.slnf", "."),
            second: ("beta", "same.slnf", null));

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("alpha");
        error.Message.ShouldContain("beta");
    }

    [Fact]
    public void Load_BackslashFolderThatIsTheDefaultFolder_FailsNamingBothFilters()
    {
        // The JSON text holds sub\\.. which reads as sub\.., and a backslash separates folder segments.
        string configPath = WriteTwoFilters(
            first: ("alpha", "same.slnf", "sub\\\\.."),
            second: ("beta", "same.slnf", null));

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("alpha");
        error.Message.ShouldContain("beta");
    }

    [Fact]
    public void Load_SameFileNameInDifferentFolders_Loads()
    {
        string configPath = WriteTwoFilters(
            first: ("alpha", "same.slnf", "one"),
            second: ("beta", "same.slnf", "two"));

        SlnfGenConfig config = ResultAssertions.ValueOf(new JsonConfigLoader().Load(configPath));

        config.Filters.Count.ShouldBe(2);
    }

    private string WriteTwoFilters(
        (string Name, string? FileName, string? Folder) first,
        (string Name, string? FileName, string? Folder) second)
    {
        return directory.WriteText(
            "slnfgen.json",
            $$"""
            {
              "solution": "App.sln",
              "filters": [
                { "name": "{{first.Name}}", "output": { {{OutputJson(first.FileName, first.Folder)}} } },
                { "name": "{{second.Name}}", "output": { {{OutputJson(second.FileName, second.Folder)}} } }
              ]
            }
            """);
    }

    private static string OutputJson(string? fileName, string? folder)
    {
        List<string> members = [];
        if (folder is not null)
        {
            members.Add($"\"directory\": \"{folder}\"");
        }

        if (fileName is not null)
        {
            members.Add($"\"fileName\": \"{fileName}\"");
        }

        return string.Join(", ", members);
    }
}
