using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.Infrastructure.Tests.Support;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// The security adversary's checklist for the msbuildSdks reader (accuracy-gaps T8): the repository chooses the SDK's name and
/// version, so both are refused unless they are plain path segments, and nothing outside the package folder, no link, no special
/// file and no file over the size limit is read. Each refusal is GEN009 or the GEN006 of an unreadable import, never a silent miss.
/// </summary>
public sealed class MSBuildSdkHostileTests : IDisposable
{
    private const int BoundSeconds = 60;

    private readonly MSBuildSdkRepository repository = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        repository.Dispose();
    }

    [Theory]
    [InlineData("../../evil")]
    [InlineData("..\\\\..\\\\evil")]
    [InlineData("/etc")]
    [InlineData("..")]
    [InlineData("a/b")]
    [InlineData("C:evil")]
    public void NameThatIsNotAPlainPackageId_IsNotRead_AndNoPathIsLookedAt(string jsonName)
    {
        // The name in global.json and in the import is the same text: the JSON escapes are decoded by the reader of global.json, and the
        // XML attribute holds the decoded text. A control character cannot be written in XML, so it is checked through the version.
        string name = System.Text.Json.JsonSerializer.Deserialize<string>($"\"{jsonName}\"")!;
        repository.Solution.WriteText("global.json", $"{{ \"msbuild-sdks\": {{ \"{jsonName}\": \"{MSBuildSdkRepository.Version}\" }} }}");
        repository.Solution.WriteText("Directory.Build.props", PlainFile($"<Import Project=\"Sdk.props\" Sdk=\"{XmlText(name)}\" />"));
        RecordingPackageProbe probe = new();

        ProjectReferences references = repository.ReadWith(new EvaluationRun { PackageProbe = probe }, repository.OptionOn());

        probe.Paths.ShouldBeEmpty();
        Edges(references).ShouldBeEmpty();
        UnresolvedReference sdk = Findings(references, UnresolvedReferenceKind.SdkNotRead).ShouldHaveSingleItem();
        sdk.Reason.ShouldContain("not a plain NuGet package id or version");
        (sdk.Include + sdk.Reason).ShouldNotContain(character => char.IsControl(character));
    }

    [Theory]
    [InlineData("../../../tools")]
    [InlineData("1.0.0/../../x")]
    [InlineData("[1.0,2.0)")]
    [InlineData("1.*")]
    [InlineData("*")]
    [InlineData("1.0.0\\u0000")]
    [InlineData("1.0.0\\u001b[31m")]
    public void VersionThatIsNotAnExactVersion_IsNotRead_AndNoPathIsLookedAt(string jsonVersion)
    {
        repository.Solution.WriteText("global.json", $"{{ \"msbuild-sdks\": {{ \"{MSBuildSdkRepository.Arcade}\": \"{jsonVersion}\" }} }}");
        repository.WriteArcade(MSBuildSdkRepository.Version);
        RecordingPackageProbe probe = new();

        ProjectReferences references = repository.ReadWith(new EvaluationRun { PackageProbe = probe }, repository.OptionOn());

        probe.Paths.ShouldBeEmpty();
        Edges(references).ShouldBeEmpty();
        UnresolvedReference sdk = Findings(references, UnresolvedReferenceKind.SdkNotRead).ShouldHaveSingleItem();
        sdk.Reason.ShouldContain("not a plain NuGet package id or version");
        (sdk.Include + sdk.Reason).ShouldNotContain(character => char.IsControl(character));
    }

    [Fact]
    public void OverlongName_IsNotRead()
    {
        // NuGet ids are at most 100 characters.
        string name = new('a', 101);
        repository.Solution.WriteText("global.json", MSBuildSdkRepository.GlobalJson(name, MSBuildSdkRepository.Version));
        repository.Solution.WriteText("Directory.Build.props", PlainFile($"<Import Project=\"Sdk.props\" Sdk=\"{name}\" />"));

        ProjectReferences references = repository.Read(repository.OptionOn());

        Findings(references, UnresolvedReferenceKind.SdkNotRead).ShouldHaveSingleItem()
            .Reason.ShouldContain("not a plain NuGet package id or version");
    }

    [Fact]
    public void PackageFolderThatIsALink_IsNotRead()
    {
        FileGuardRuns.SkipUnlessLinux();

        repository.WriteArcade(MSBuildSdkRepository.Version);
        string link = Path.Combine(repository.Solution.FullPath, "packages-link");
        SpecialFiles.CreateSymlink(link, repository.Packages.FullPath);

        ProjectReferences references = repository.Read(Properties((Contracts.Configuration.SlnfGenConfig.MSBuildSdksFolderProperty, link)));

        Edges(references).ShouldBeEmpty();
        UnresolvedReference sdk = Findings(references, UnresolvedReferenceKind.SdkNotRead).ShouldHaveSingleItem();
        sdk.Reason.ShouldContain("symbolic link");
        sdk.Reason.ShouldNotContain(link);
    }

    [Theory]
    [InlineData("id")]
    [InlineData("version")]
    [InlineData("sdk")]
    [InlineData("targets")]
    [InlineData("file")]
    public void LinkBelowThePackageFolder_IsNotRead(string which)
    {
        FileGuardRuns.SkipUnlessLinux();

        // The real package lives outside the folder; a link inside the folder points at it.
        using SlnfGen.TestSupport.TempDirectory elsewhere = new();
        elsewhere.WriteText("pkg/sdk/Sdk.props", PlainFile(
            "<PropertyGroup><NetCurrent>net12.0</NetCurrent></PropertyGroup>"));
        string version = repository.PackagePath(MSBuildSdkRepository.Version);
        switch (which)
        {
            case "id":
                elsewhere.WriteText($"idpkg/{MSBuildSdkRepository.Version}/sdk/Sdk.props", PlainFile(
                    "<PropertyGroup><NetCurrent>net12.0</NetCurrent></PropertyGroup>"));
                SpecialFiles.CreateSymlink(Path.GetDirectoryName(version)!, Path.Combine(elsewhere.FullPath, "idpkg"));
                break;
            case "version":
                Directory.CreateDirectory(Path.GetDirectoryName(version)!);
                SpecialFiles.CreateSymlink(version, Path.Combine(elsewhere.FullPath, "pkg"));
                break;
            case "sdk":
                Directory.CreateDirectory(version);
                SpecialFiles.CreateSymlink(Path.Combine(version, "sdk"), Path.Combine(elsewhere.FullPath, "pkg", "sdk"));
                break;
            case "targets":
                elsewhere.WriteText("pkg/sdk/Sdk.targets", PlainFile("<PropertyGroup><Targets>yes</Targets></PropertyGroup>"));
                repository.WritePackageFile(MSBuildSdkRepository.Version, "sdk/Sdk.props", PlainFile(
                    "<PropertyGroup><NetCurrent>net12.0</NetCurrent></PropertyGroup>"));
                SpecialFiles.CreateSymlink(
                    Path.Combine(version, "sdk", "Sdk.targets"),
                    Path.Combine(elsewhere.FullPath, "pkg", "sdk", "Sdk.targets"));
                break;
            default:
                Directory.CreateDirectory(Path.Combine(version, "sdk"));
                SpecialFiles.CreateSymlink(Path.Combine(version, "sdk", "Sdk.props"), Path.Combine(elsewhere.FullPath, "pkg", "sdk", "Sdk.props"));
                break;
        }

        ProjectReferences references = repository.Read(repository.OptionOn());

        Edges(references).ShouldBeEmpty();
        Findings(references, UnresolvedReferenceKind.SdkNotRead).ShouldHaveSingleItem().Reason.ShouldContain("symbolic link");
    }

    [Fact]
    public void PackageFolderThatIsNotAFullPath_IsNotRead()
    {
        // A relative folder is refused by its own reason. Without that check, the folder would be searched from the working directory.
        repository.WriteArcade(MSBuildSdkRepository.Version);

        ProjectReferences references = repository.Read(Properties((Contracts.Configuration.SlnfGenConfig.MSBuildSdksFolderProperty, "relative/packages")));

        Edges(references).ShouldBeEmpty();
        Findings(references, UnresolvedReferenceKind.SdkNotRead).ShouldHaveSingleItem()
            .Reason.ShouldContain("not a full path");
    }

    [Fact]
    public async Task SdkPropsThatIsANamedPipe_IsNotOpened_AndTheRunFinishes()
    {
        FileGuardRuns.SkipUnlessLinux();

        Directory.CreateDirectory(repository.PackagePath($"{MSBuildSdkRepository.Version}/sdk"));
        SpecialFiles.CreateFifo(repository.PackagePath($"{MSBuildSdkRepository.Version}/sdk/Sdk.props"));

        ProjectReferences? references = null;
        bool finished = await WithinBound.FinishesAsync(() => references = repository.Read(repository.OptionOn()), BoundSeconds);

        // The file is outside the solution, so the finding names its path and says that it could not be read, with no type or size,
        // as for any import outside the solution (import-following design, "Security").
        finished.ShouldBeTrue();
        Edges(references!).ShouldBeEmpty();
        string reason = Findings(references!, UnresolvedReferenceKind.ImportUnreadable).ShouldHaveSingleItem().Reason;
        reason.ShouldContain("could not be read");
        reason.ShouldNotContain("pipe");
    }

    [Fact]
    public void SdkPropsLargerThanTheLimit_IsNotRead()
    {
        // The limit of imported files is 10 MB (FileSizeLimits.ImportedFileBytes); one byte more is refused before it is read.
        Directory.CreateDirectory(repository.PackagePath($"{MSBuildSdkRepository.Version}/sdk"));
        SpecialFiles.CreateSparseFile(repository.PackagePath($"{MSBuildSdkRepository.Version}/sdk/Sdk.props"), (10L * 1024 * 1024) + 1);

        ProjectReferences references = repository.Read(repository.OptionOn());

        Edges(references).ShouldBeEmpty();
        string reason = Findings(references, UnresolvedReferenceKind.ImportUnreadable).ShouldHaveSingleItem().Reason;
        reason.ShouldContain("could not be read");
        reason.ShouldNotContain("bytes");
    }

    [Fact]
    public void MissingPackageFolder_IsReportedWithoutItsPath()
    {
        string missing = Path.Combine(repository.Packages.FullPath, "does-not-exist");

        ProjectReferences references = repository.Read(Properties((Contracts.Configuration.SlnfGenConfig.MSBuildSdksFolderProperty, missing)));

        UnresolvedReference sdk = Findings(references, UnresolvedReferenceKind.SdkNotRead).ShouldHaveSingleItem();
        sdk.Reason.ShouldContain("package folder was not found");
        sdk.Reason.ShouldNotContain(missing);
    }

    [Fact]
    public void CyclicImportsInsideTheSdk_AreReportedOnce_AndTheRestIsRead()
    {
        // Sdk.props imports a.props, which defines NetCurrent and imports Sdk.props again: the repeat closes a cycle and is not read.
        repository.WritePackageFile(MSBuildSdkRepository.Version, "sdk/Sdk.props", PlainFile(
            "<Import Project=\"$(MSBuildThisFileDirectory)a.props\" />"));
        repository.WritePackageFile(MSBuildSdkRepository.Version, "sdk/a.props", PlainFile(
            "<PropertyGroup><NetCurrent>net12.0</NetCurrent></PropertyGroup><Import Project=\"$(MSBuildThisFileDirectory)Sdk.props\" />"));

        ProjectReferences references = repository.Read(repository.OptionOn());

        Edges(references).ShouldBeSamePathsAs(["B/B.csproj"]);
        Findings(references, UnresolvedReferenceKind.ImportCycle).ShouldHaveSingleItem();
    }

    [Fact]
    public void ImportsInsideTheSdk_CountTowardTheDepthLimit()
    {
        // Sdk.props starts a chain of 20 nested imports; the evaluator reads at most 16 levels (PropertyPass.MaxDepth), so one
        // ImportLimit finding is reported, as for a chain in the repository.
        const int chainLength = 20;
        repository.WritePackageFile(MSBuildSdkRepository.Version, "sdk/Sdk.props", PlainFile(
            "<Import Project=\"$(MSBuildThisFileDirectory)l1.props\" />"));
        for (int level = 1; level <= chainLength; level++)
        {
            repository.WritePackageFile(MSBuildSdkRepository.Version, $"sdk/l{level}.props", PlainFile(
                $"<Import Project=\"$(MSBuildThisFileDirectory)l{level + 1}.props\" />"));
        }

        ProjectReferences references = repository.Read(repository.OptionOn());

        Findings(references, UnresolvedReferenceKind.ImportLimit).ShouldHaveSingleItem().Reason.ShouldContain("deeper than 16");
    }

    private static string XmlText(string text)
    {
        return System.Security.SecurityElement.Escape(text)!;
    }
}
