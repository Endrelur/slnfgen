using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks that generate, doctor and init print a control character from a configured path as harmless text. The path
/// is in the configuration file, because a path with a control character cannot be written in a solution file.
/// </summary>
public sealed class TerminalControlEndToEndTests : IDisposable
{
    private const string HostilePath = "Missing\\u001b]52;c;x\\u0007\\u001b[2J.slnx";

    private readonly TempDirectory folder = new();

    /// <summary>
    /// Removes the folder that the test used.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Fact]
    public void Generate_SolutionPathWithControlCharacters_PrintsNoControlCharacter()
    {
        string configPath = WriteConfig();

        CliRunResult result = CliTestHost.WithRealUseCases().Run("generate", configPath);

        AssertNoControlCharacters(result.Output);
        result.Output.ShouldContain("Missing?]52;c;x??[2J.slnx");
    }

    [Fact]
    public void Doctor_SolutionPathWithControlCharacters_PrintsNoControlCharacter()
    {
        string configPath = WriteConfig();

        CliRunResult result = CliTestHost.WithRealUseCases().Run("doctor", configPath);

        AssertNoControlCharacters(result.Output);
        result.Output.ShouldContain("Missing?]52;c;x??[2J.slnx");
    }

    [Fact]
    public void Init_SolutionPathWithControlCharacters_PrintsNoControlCharacter()
    {
        CliRunResult result = CliTestHost.WithRealUseCases().Run("init", "-s", "Missing\u001b]52;c;x\u0007.slnx", "-o", folder.FullPath);

        AssertNoControlCharacters(result.Output);
    }

    private string WriteConfig()
    {
        return folder.WriteText(
            "slnfgen.json",
            $"{{ \"solution\": \"{HostilePath}\", \"filters\": [ {{ \"name\": \"all\" }} ] }}");
    }

    private static void AssertNoControlCharacters(string output)
    {
        output.Any(IsForbidden).ShouldBeFalse("text output must not contain control characters other than tab and newline");
    }

    private static bool IsForbidden(char character)
    {
        bool isAllowed = character is '\t' or '\n' or '\r';
        return !isAllowed && (character < ' ' || character == '\u007f');
    }
}
