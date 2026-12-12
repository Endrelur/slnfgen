using Shouldly;
using Xunit;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Checks that the working folder is replaced in every spelling the output can use, so that expected output is the same on
/// Windows, where a message can show the folder with forward slashes, and on Linux.
/// </summary>
public sealed class WorkFolderTextTests
{
    [Fact]
    public void Replace_FolderSpelledWithForwardSlashes_IsReplaced()
    {
        const string folder = "C:\\Users\\runner\\main";
        const string output = "Project file 'C:/Users/runner/main/src/D/D.csproj' is not valid XML";

        WorkFolderText.Replace(output, folder).ShouldBe("Project file '{WORKDIR}/src/D/D.csproj' is not valid XML");
    }

    [Fact]
    public void Replace_FolderEscapedInsideJson_IsReplaced()
    {
        const string folder = "C:\\Users\\runner\\main";
        const string output = "\"outputPath\": \"C:\\\\Users\\\\runner\\\\main/all.slnf\"";

        WorkFolderText.Replace(output, folder).ShouldBe("\"outputPath\": \"{WORKDIR}/all.slnf\"");
    }

    [Fact]
    public void Replace_FolderWithThePlatformSeparators_IsReplaced()
    {
        const string folder = "C:\\Users\\runner\\main";
        const string output = "Read 'C:\\Users\\runner\\main\\src\\D\\D.csproj'";

        WorkFolderText.Replace(output, folder).ShouldBe("Read '{WORKDIR}\\src\\D\\D.csproj'");
    }
}
