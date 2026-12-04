using Shouldly;
using Xunit;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Checks that the operating system's wording for an unreadable file is replaced the same way on every platform, and that the
/// rest of the message is left as it is.
/// </summary>
public sealed class OsErrorTextTests
{
    private const string Expected = "Imported file 'src/C/missing/Common.props' could not be accessed: {OS-ERROR}. The references in that file are unknown, so a filter may lack a dependency.";

    [Fact]
    public void Normalise_WindowsWording_BecomesThePlaceholder()
    {
        const string windows = "Imported file 'src/C/missing/Common.props' could not be accessed: Could not find a part of the path '{WORKDIR}\\src\\C\\missing\\Common.props'. The references in that file are unknown, so a filter may lack a dependency.";

        OsErrorText.Normalise(windows).ShouldBe(Expected);
    }

    [Fact]
    public void Normalise_LinuxWording_BecomesTheSamePlaceholder()
    {
        const string linux = "Imported file 'src/C/missing/Common.props' could not be accessed: No such file or directory. The references in that file are unknown, so a filter may lack a dependency.";

        OsErrorText.Normalise(linux).ShouldBe(Expected);
    }

    [Fact]
    public void Normalise_JsonEscapedWindowsWording_KeepsTheRestOfTheMessageEscaped()
    {
        const string json = "\"message\":\"Imported file \\u0027src/C/missing/Common.props\\u0027 could not be accessed: Could not find a part of the path \\u0027{WORKDIR}\\\\src\\\\C\\\\missing\\\\Common.props\\u0027. The references in that file are unknown\"";

        OsErrorText.Normalise(json).ShouldBe("\"message\":\"Imported file \\u0027src/C/missing/Common.props\\u0027 could not be accessed: {OS-ERROR}. The references in that file are unknown\"");
    }

    [Fact]
    public void Normalise_TextWithoutTheWording_IsUnchanged()
    {
        const string text = "GEN003 error: Project 'src/D/D.csproj' could not be read: Project file '{WORKDIR}/src/D/D.csproj' is not valid XML.";

        OsErrorText.Normalise(text).ShouldBe(text);
    }
}
