using Shouldly;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Configuration;
using SlnfGen.Infrastructure.Tests.Support;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Configuration;

/// <summary>
/// Checks that the config loader accepts the JSON with comments and trailing commas that the format allows, and fails
/// with the config-not-found code for a missing file.
/// </summary>
public sealed class JsonConfigLoaderSyntaxTests : IDisposable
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
    public void Load_CommentsAndTrailingCommas_Loads()
    {
        string configPath = directory.WriteText("slnfgen.json", """
            {
              // The solution for every filter.
              "solution": "App.sln",
              "filters": [
                {
                  "name": "all", /* every project */
                  "include": [],
                },
              ],
            }
            """);

        SlnfGenConfig config = ResultAssertions.ValueOf(new JsonConfigLoader().Load(configPath));

        config.Filters[0].Name.ShouldBe("all");
    }

    [Fact]
    public void Load_MissingFile_FailsWithConfigNotFound()
    {
        string configPath = directory.PathOf("missing.json");

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigNotFound);
        error.Path.ShouldBe(configPath);
    }
}
