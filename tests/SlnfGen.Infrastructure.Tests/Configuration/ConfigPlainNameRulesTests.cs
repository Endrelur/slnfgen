using Shouldly;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Configuration;
using SlnfGen.TestSupport;
using System.Text.Json;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Configuration;

/// <summary>
/// Checks the character rules that a filter name and an output file name share, and the Windows device names that an
/// output file name may not take. Each failure names the JSON path of the value that broke the rule.
/// </summary>
public sealed class ConfigPlainNameRulesTests : IDisposable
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
    [InlineData("colon:name")]
    [InlineData("right\u202Etoleft")]
    [InlineData("zero\u200Bwidth")]
    [InlineData("tab\tname")]
    [InlineData("nul\u0000name")]
    public void Load_NameWithForbiddenCharacter_FailsNamingTheJsonPath(string name)
    {
        string configPath = WriteFilter(name: name, fileName: null);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("$.filters[0].name");
    }

    [Theory]
    [InlineData("colon:name.slnf")]
    [InlineData("right\u202Etoleft.slnf")]
    [InlineData("bell\u0007name.slnf")]
    [InlineData("CON.slnf")]
    [InlineData("con.SLNF")]
    [InlineData("nul.slnf")]
    [InlineData("Prn.txt.slnf")]
    [InlineData("aux.backup.slnf")]
    [InlineData("COM1.slnf")]
    [InlineData("com9.old.slnf")]
    [InlineData("LPT1.slnf")]
    [InlineData("lpt9.slnf")]
    [InlineData("CON .slnf")]
    [InlineData("NUL..slnf")]
    public void Load_OutputFileNameThatBreaksTheRules_FailsNamingTheJsonPath(string fileName)
    {
        string configPath = WriteFilter(name: "backend", fileName: fileName);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("$.filters[0].output.fileName");
    }

    [Theory]
    [InlineData("CON")]
    [InlineData("nul")]
    [InlineData("COM1")]
    [InlineData("lpt9")]
    public void Load_NameThatWouldBecomeADeviceFileName_FailsNamingTheJsonPath(string name)
    {
        string configPath = WriteFilter(name: name, fileName: null);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("$.filters[0].name");
    }

    [Theory]
    [InlineData("my app")]
    [InlineData("my.app")]
    [InlineData("Ünïcode Ärger")]
    [InlineData("CONSOLE")]
    [InlineData("COM10")]
    [InlineData("auxiliary")]
    public void Load_PlainNameThatIsAllowed_Loads(string name)
    {
        string configPath = WriteFilter(name: name, fileName: null);

        SlnfGenConfig config = ResultAssertions.ValueOf(new JsonConfigLoader().Load(configPath));

        config.Filters[0].Name.ShouldBe(name);
    }

    [Theory]
    [InlineData("my app.slnf")]
    [InlineData("my.app.slnf")]
    [InlineData("Ünïcode.slnf")]
    [InlineData("CONSOLE.slnf")]
    [InlineData("COM10.slnf")]
    [InlineData("null.slnf")]
    public void Load_PlainOutputFileNameThatIsAllowed_Loads(string fileName)
    {
        string configPath = WriteFilter(name: "backend", fileName: fileName);

        SlnfGenConfig config = ResultAssertions.ValueOf(new JsonConfigLoader().Load(configPath));

        config.Filters[0].Output!.FileName.ShouldBe(fileName);
    }

    private string WriteFilter(string name, string? fileName)
    {
        string nameJson = JsonSerializer.Serialize(name);
        string output = fileName is null ? string.Empty : $", \"output\": {{ \"fileName\": {JsonSerializer.Serialize(fileName)} }}";
        return directory.WriteText("slnfgen.json", $"{{ \"solution\": \"App.sln\", \"filters\": [ {{ \"name\": {nameJson}{output} }} ] }}");
    }
}
