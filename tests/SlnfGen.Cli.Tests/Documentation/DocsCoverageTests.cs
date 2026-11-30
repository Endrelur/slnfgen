using Shouldly;
using SlnfGen.Cli.Tests.Support;
using Xunit;

namespace SlnfGen.Cli.Tests.Documentation;

/// <summary>
/// Checks that the command reference documents every command, and every option that the real help of each command
/// shows. The help is read from the command application, so a new option that is not documented fails this test.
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
        CommandReference.HasSectionFor(CommandReference.Text(), command).ShouldBeTrue(customMessage: command);
    }

    [Theory]
    [MemberData(nameof(Commands))]
    public void CommandReference_DocumentsEveryLongOptionOfTheCommandHelp(string command)
    {
        string help = RunHelp(command);

        List<string> missing = CommandReference.MissingLongOptions(help, CommandReference.Text());

        missing.ShouldBeEmpty(customMessage: $"Options of '{command}' missing from docs/commands.md");
    }

    [Theory]
    [MemberData(nameof(Commands))]
    public void CommandReference_DocumentsEveryShortOptionOfTheCommandHelp(string command)
    {
        string help = RunHelp(command);

        List<string> missing = CommandReference.MissingShortOptions(help, CommandReference.Text());

        missing.ShouldBeEmpty(customMessage: $"Short options of '{command}' missing from docs/commands.md");
    }

    private static string RunHelp(string? command)
    {
        var host = CliTestHost.WithSubstitutes();
        CliRunResult result = command is null ? host.Run("--help") : host.Run(command, "--help");
        result.ExitCode.ShouldBe(expected: 0);
        return result.Output;
    }
}
