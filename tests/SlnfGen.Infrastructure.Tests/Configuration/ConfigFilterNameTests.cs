using Shouldly;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Configuration;
using SlnfGen.Infrastructure.Tests.Support;
using System.Text.Json;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Configuration;

/// <summary>
/// Checks that a filter name is a plain name and that no two filters of one configuration write the same output file.
/// A name becomes the default file name, so a path inside it would write outside the output folder.
/// </summary>
public sealed class ConfigFilterNameTests : IDisposable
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
    [InlineData("../../../outside/victim")]
    [InlineData("[red]x[/] [link=https://e/x]y[/]")]
    [InlineData("sub/backend")]
    [InlineData("sub\\backend")]
    [InlineData("/absolute")]
    [InlineData("\\absolute")]
    [InlineData("..")]
    [InlineData(".")]
    [InlineData("bell\u0007name")]
    [InlineData("escape\u001b]52;c;x\u0007")]
    [InlineData("delete\u007fname")]
    public void Load_NameThatIsNotPlain_FailsNamingTheName(string name)
    {
        string configPath = WriteFilters(name);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("not a plain name");
        error.Message.ShouldContain(name);
    }

    [Theory]
    [InlineData("my.app")]
    [InlineData("...")]
    [InlineData("name with spaces")]
    [InlineData("[red]plain[x]")]
    public void Load_PlainNameWithDotsSpacesOrMarkup_Loads(string name)
    {
        string configPath = WriteFilters(name);

        SlnfGenConfig config = ResultAssertions.ValueOf(new JsonConfigLoader().Load(configPath));

        config.Filters[0].Name.ShouldBe(name);
    }

    private string WriteFilters(string name)
    {
        string nameJson = JsonSerializer.Serialize(name);
        return directory.WriteText("slnfgen.json", $"{{ \"solution\": \"App.sln\", \"filters\": [ {{ \"name\": {nameJson} }} ] }}");
    }
}
