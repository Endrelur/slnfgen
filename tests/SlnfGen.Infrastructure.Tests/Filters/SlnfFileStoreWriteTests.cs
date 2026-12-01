using Shouldly;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Filters;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using System.Text;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Filters;

/// <summary>
/// Checks the exact bytes that the filter store writes for a filter in the Visual Studio layout.
/// </summary>
public sealed class SlnfFileStoreWriteTests : IDisposable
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
    public void Write_TwoProjects_WritesTheVisualStudioFormatExactly()
    {
        string slnfPath = directory.PathOf("filters/backend.slnf");
        var filter = SolutionFilter.Create(
            solutionPath: "../src/MyApp.slnx",
            projects: [ProjectPath.From("src/Api/Api.csproj"), ProjectPath.From("src/Core/Core.csproj")]);

        ResultAssertions.ValueOf(new SlnfFileStore().Write(slnfPath, filter));

        File.ReadAllText(slnfPath).ShouldBe(
            "{\n"
            + "  \"solution\": {\n"
            + "    \"path\": \"..\\\\src\\\\MyApp.slnx\",\n"
            + "    \"projects\": [\n"
            + "      \"src\\\\Api\\\\Api.csproj\",\n"
            + "      \"src\\\\Core\\\\Core.csproj\"\n"
            + "    ]\n"
            + "  }\n"
            + "}\n");
    }

    [Fact]
    public void Write_Output_IsUtf8WithoutByteOrderMarkAndLfLineEndings()
    {
        string slnfPath = directory.PathOf("backend.slnf");
        var filter = SolutionFilter.Create("App.slnx", [ProjectPath.From("Endré/Endré.csproj")]);

        ResultAssertions.ValueOf(new SlnfFileStore().Write(slnfPath, filter));

        byte[] bytes = File.ReadAllBytes(slnfPath);
        bytes.ShouldNotContain((byte)'\r');
        bytes[^1].ShouldBe((byte)'\n');
        Encoding.UTF8.GetString(bytes).ShouldContain("Endré");
    }

    [Fact]
    public void Write_MissingDirectory_CreatesTheDirectory()
    {
        string slnfPath = directory.PathOf("deep/nested/backend.slnf");

        ResultAssertions.ValueOf(new SlnfFileStore().Write(slnfPath, SolutionFilter.Create("App.slnx", [])));

        File.Exists(slnfPath).ShouldBeTrue();
    }

    [Fact]
    public void Write_Success_LeavesNoTemporaryFileBehind()
    {
        string slnfPath = directory.PathOf("filters/backend.slnf");

        ResultAssertions.ValueOf(new SlnfFileStore().Write(slnfPath, SolutionFilter.Create("App.slnx", [])));

        Directory.GetFiles(directory.PathOf("filters")).ShouldBeSamePathsAs([slnfPath]);
    }
}
