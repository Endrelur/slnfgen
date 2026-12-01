namespace SlnfGen.Infrastructure.Tests.Solutions;

/// <summary>
/// The solution texts that the library agreement tests read with both readers, and the texts that both readers refuse.
/// </summary>
internal static class SlnxAgreementSamples
{
    public const string ProjectsAtTheRoot = """
        <Solution>
          <Project Path="src/A/A.csproj" />
          <Project Path="src/B/B.fsproj" />
        </Solution>
        """;

    public const string BackslashPaths = """
        <Solution>
          <Project Path="src\A\A.csproj" />
          <Project Path="src\B\B.vbproj" />
        </Solution>
        """;

    public const string ForwardSlashPaths = """
        <Solution>
          <Project Path="src/A/A.csproj" />
          <Project Path="./src/B/B.csproj" />
        </Solution>
        """;

    public const string ParentSegments = """
        <Solution>
          <Folder Name="/x/">
            <Project Path="..\Outside\O.csproj" />
            <Project Path="../Lib/L.csproj" />
          </Folder>
          <Project Path="src/a/../A/A.csproj" />
        </Solution>
        """;

    public const string FolderNamesFiveLevelsDeep = """
        <Solution>
          <Folder Name="/d1/"><Project Path="d1/P1.csproj" /></Folder>
          <Folder Name="/d1/d2/"><Project Path="d1/d2/P2.csproj" /></Folder>
          <Folder Name="/d1/d2/d3/"><Project Path="d1/d2/d3/P3.csproj" /></Folder>
          <Folder Name="/d1/d2/d3/d4/"><Project Path="d1/d2/d3/d4/P4.csproj" /></Folder>
          <Folder Name="/d1/d2/d3/d4/d5/"><Project Path="d1/d2/d3/d4/d5/P5.csproj" /></Folder>
        </Solution>
        """;

    public const string FoldersNestedInFolders = """
        <Solution>
          <Project Path="root/Root.csproj" />
          <Folder Name="/outer/">
            <Folder Name="/outer/inner/"><Project Path="outer/inner/Deep.csproj" /></Folder>
          </Folder>
        </Solution>
        """;

    public const string UnicodeNames = """
        <Solution>
          <Folder Name="/Ünï/">
            <Project Path="src/Ünï/Ünï.csproj" />
            <Project Path="src/日本/日本.csproj" />
          </Folder>
        </Solution>
        """;

    public const string ProjectWithChildren = """
        <Solution>
          <Project Path="a/a.csproj" Type="{00000000-0000-0000-0000-000000000000}" Id="x">
            <Platform Solution="*|*" Project="x86" />
            <BuildType Solution="Debug|*" Project="Debug" />
            <Build Solution="*|*" />
            <Deploy Solution="*|*" />
          </Project>
          <Project Path="b/b.csproj" />
        </Solution>
        """;

    public const string ProjectInsideProject = """
        <Solution>
          <Project Path="a/a.csproj"><Project Path="b/b.csproj" /></Project>
        </Solution>
        """;

    public const string ProjectsUnderConfigurationsAndFiles = """
        <Solution>
          <Configurations><Project Path="c/c.csproj" /></Configurations>
          <File Path=".editorconfig" />
          <Project Path="a/a.csproj" />
        </Solution>
        """;

    public const string EmptySolution = "<Solution />";

    public const string SamePathTwice = """
        <Solution>
          <Project Path="src/App/App.csproj" />
          <Project Path="src/App/App.csproj" />
        </Solution>
        """;

    public const string SamePathOtherSeparatorsAndCase = """
        <Solution>
          <Project Path="src\App\App.csproj" />
          <Project Path="SRC/app/APP.csproj" />
        </Solution>
        """;

    public const string SamePathThroughParentSegment = """
        <Solution>
          <Project Path="a/a.csproj" />
          <Project Path="a/../a/a.csproj" />
        </Solution>
        """;

    public const string ProjectWithoutPath = """
        <Solution>
          <Project Type="{00000000-0000-0000-0000-000000000000}" />
        </Solution>
        """;

    public const string ProjectWithEmptyPath = """
        <Solution>
          <Project Path="" />
        </Solution>
        """;

    public const string LowerCasePathAttribute = """
        <Solution>
          <Project path="a/a.csproj" />
        </Solution>
        """;

    public const string RootElementIsNotSolution = """
        <Root>
          <Project Path="a/a.csproj" />
        </Root>
        """;

    public const string EmptyFile = "";

    public const string SameNameDifferentExtensionInRoot = """
        <Solution>
          <Project Path="x/Util.csproj" />
          <Project Path="y/Util.vbproj" />
        </Solution>
        """;

    public const string SameNameDifferentCaseInFolder = """
        <Solution>
          <Folder Name="/f/">
            <Project Path="x/util.csproj" />
            <Project Path="y/Util.csproj" />
          </Folder>
        </Solution>
        """;

    public const string SameNameInRootAndInFolder = """
        <Solution>
          <Project Path="x/Util.csproj" />
          <Folder Name="/f/">
            <Project Path="y/Util.csproj" />
          </Folder>
        </Solution>
        """;

    public const string SameNameThroughParentSegment = """
        <Solution>
          <Project Path="a/a.csproj" />
          <Project Path="a/../a/b/a.csproj" />
        </Solution>
        """;

    public const string SameFolderNameTwice = """
        <Solution>
          <Folder Name="/f/">
            <Project Path="x/X.csproj" />
          </Folder>
          <Folder Name="/f/">
            <Project Path="y/Y.csproj" />
          </Folder>
        </Solution>
        """;

    public const string FolderNameWithoutTrailingSlash = """
        <Solution>
          <Folder Name="/f">
            <Project Path="x/X.csproj" />
          </Folder>
        </Solution>
        """;

    public const string FolderNameWithoutLeadingSlash = """
        <Solution>
          <Folder Name="f/">
            <Project Path="x/X.csproj" />
          </Folder>
        </Solution>
        """;

    public const string FolderNameIsOneSlash = """
        <Solution>
          <Folder Name="/">
            <Project Path="x/X.csproj" />
          </Folder>
        </Solution>
        """;

    public const string FolderNameWithDoubleSlash = """
        <Solution>
          <Folder Name="//f//">
            <Project Path="x/X.csproj" />
          </Folder>
        </Solution>
        """;
}
