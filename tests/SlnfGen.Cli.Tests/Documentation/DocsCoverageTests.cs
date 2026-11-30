using Shouldly;
using SlnfGen.Cli.Tests.Support;
using Xunit;

namespace SlnfGen.Cli.Tests.Documentation;

/// <summary>
/// Checks that the command reference has a section for every command, and that each section documents every option that
/// the real help of its command shows. The help is read from the command application, so a new option that is not
/// documented in its command's section fails this test.
/// </summary>
public sealed class DocsCoverageTests
{
    private static readonly string[] DocumentedCommands = ["generate", "doctor", "init", "schema"];

    /// <summary>
    /// Lists the commands that the reference documents.
    /// </summary>
    /// <returns>The name of each command.</returns>
    public static TheoryData<string> Commands()
    {
        return new TheoryData<string>(DocumentedCommands);
    }

    [Fact]
    public void RootHelp_ListsEveryDocumentedCommand()
    {
        string rootHelp = RunHelp(command: null);

        foreach (string command in DocumentedCommands)
        {
            rootHelp.ShouldContain(command);
        }
    }

    [Theory]
    [MemberData(nameof(Commands))]
    public void CommandReference_HasASectionForTheCommand(string command)
    {
        CommandReference.SectionFor(CommandReference.Text(), command).ShouldNotBeNull(customMessage: command);
    }

    [Theory]
    [MemberData(nameof(Commands))]
    public void CommandSection_DocumentsEveryLongOptionOfTheCommandHelp(string command)
    {
        string help = RunHelp(command);
        string section = SectionOf(command);

        List<string> missing = CommandReference.MissingLongOptions(help, section);

        missing.ShouldBeEmpty(customMessage: $"Options of '{command}' missing from its section in docs/commands.md");
    }

    [Theory]
    [MemberData(nameof(Commands))]
    public void CommandSection_DocumentsEveryShortOptionOfTheCommandHelp(string command)
    {
        string help = RunHelp(command);
        string section = SectionOf(command);

        List<string> missing = CommandReference.MissingShortOptions(help, section);

        missing.ShouldBeEmpty(customMessage: $"Short options of '{command}' missing from its section in docs/commands.md");
    }

    private static string SectionOf(string command)
    {
        return CommandReference.SectionFor(CommandReference.Text(), command) ?? string.Empty;
    }

    private static string RunHelp(string? command)
    {
        var host = CliTestHost.WithSubstitutes();
        CliRunResult result = command is null ? host.Run("--help") : host.Run(command, "--help");
        result.ExitCode.ShouldBe(expected: 0);
        return result.Output;
    }
}
