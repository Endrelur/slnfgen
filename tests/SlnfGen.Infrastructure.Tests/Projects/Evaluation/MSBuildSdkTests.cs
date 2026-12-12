using Shouldly;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.Infrastructure.Tests.Support;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the SDKs that global.json msbuild-sdks pins (spec scenarios 61 to 63): GEN009 when the option is off or the
/// version is not in the package folder, and the reading of the pinned version's Sdk.props and Sdk.targets when it is there.
/// </summary>
public sealed class MSBuildSdkTests : IDisposable
{
    private readonly MSBuildSdkRepository repository = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        repository.Dispose();
    }

    [Fact]
    public void OptionOff_ReportsTheSdkAndVersion_NamesTheUndefinedProperty_AndLooksAtNothingOutside()
    {
        // Scenario 61: the package is in the folder, but the option is off, so the folder is never looked at: the probe sees no path,
        // and the run parses only Directory.Build.props (the project file itself is read by the reader, not by the run).
        repository.WriteArcade(MSBuildSdkRepository.Version);
        RecordingPackageProbe probe = new();
        var run = new EvaluationRun { PackageProbe = probe };

        ProjectReferences references = repository.ReadWith(run, properties: null);

        Edges(references).ShouldBeEmpty();
        probe.Paths.ShouldBeEmpty();
        run.ParsedCount.ShouldBe(1);
        UnresolvedReference sdk = Findings(references, UnresolvedReferenceKind.SdkNotRead).ShouldHaveSingleItem();
        sdk.Include.ShouldBe(MSBuildSdkRepository.Arcade);
        sdk.Reason.ShouldContain(MSBuildSdkRepository.Version);
        sdk.Reason.ShouldContain("msbuildSdks");
        UnresolvedReference undefined = references.Unresolved.Single(reference => string.Equals(reference.Include, "NetCurrent", StringComparison.Ordinal));
        undefined.Kind.ShouldBe(UnresolvedReferenceKind.UndefinedPropertyEmpty);
        IndexOf(references, undefined).ShouldBeGreaterThan(IndexOf(references, sdk), "the undefined read follows the SDK's import");
    }

    [Fact]
    public void OptionOff_AnSdkThatNoFilePinsToAVersion_IsNotReported()
    {
        // Microsoft.NET.Sdk comes with the .NET SDK and has no version anywhere: it is not a NuGet SDK, and 0.2.0's handling stays.
        repository.Solution.WriteText("Directory.Build.props", PlainFile(string.Empty));

        ProjectReferences references = repository.Read(properties: null);

        Findings(references, UnresolvedReferenceKind.SdkNotRead).ShouldBeEmpty();
    }

    [Fact]
    public void OptionOn_VersionPresent_FollowsSdkPropsAndItsImports_AndTheNameIsDefined()
    {
        // Scenario 62: Sdk.props imports ../tools/TargetFrameworkDefaults.props, which defines NetCurrent, so B is referenced.
        repository.WriteArcade(MSBuildSdkRepository.Version);

        ProjectReferences references = repository.Read(repository.OptionOn());

        Edges(references).ShouldBeSamePathsAs(["B/B.csproj"]);
        references.Unresolved.ShouldNotContain(reference => string.Equals(reference.Include, "NetCurrent", StringComparison.Ordinal));
        Findings(references, UnresolvedReferenceKind.SdkNotRead).ShouldBeEmpty();
    }

    [Fact]
    public void OptionOn_WithoutAFolder_ReadsTheNuGetPackagesVariable()
    {
        // The NuGet default for the user: NUGET_PACKAGES when it is set (the probe stands in for the environment).
        repository.WriteArcade(MSBuildSdkRepository.Version);
        RecordingPackageProbe probe = new()
        {
            NuGetPackages = repository.Packages.FullPath,
        };
        var run = new EvaluationRun { PackageProbe = probe };

        ProjectReferences references = repository.ReadWith(run, MSBuildSdkRepository.OptionOnWithTheDefaultFolder());

        Edges(references).ShouldBeSamePathsAs(["B/B.csproj"]);
        Findings(references, UnresolvedReferenceKind.SdkNotRead).ShouldBeEmpty();
    }

    [Fact]
    public void OptionOn_WithoutAFolderOrVariable_LooksBelowTheHomeFolder()
    {
        // NUGET_PACKAGES unset: ~/.nuget/packages, so nothing of the test's package folder is read.
        repository.WriteArcade(MSBuildSdkRepository.Version);
        RecordingPackageProbe probe = new()
        {
            NuGetPackages = null,
        };
        var run = new EvaluationRun { PackageProbe = probe };

        ProjectReferences references = repository.ReadWith(run, MSBuildSdkRepository.OptionOnWithTheDefaultFolder());

        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        probe.Paths.ShouldNotBeEmpty();
        probe.Paths[0].ShouldBe(Path.Combine(home, ".nuget", "packages"));
        probe.Paths.ShouldNotContain(path => path.StartsWith(repository.Packages.FullPath, StringComparison.Ordinal));
        Edges(references).ShouldBeEmpty();
    }

    [Fact]
    public void OptionOn_HomeFolderSpelledWithBackslashes_IsJoinedOneSegmentAtATime()
    {
        // The folder is built from its segments: a spelling with either separator gives the same path on every platform.
        repository.WriteArcade(MSBuildSdkRepository.Version);
        RecordingPackageProbe probe = new()
        {
            NuGetPackages = null,
        };
        var run = new EvaluationRun { PackageProbe = probe };
        var properties = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [SlnfGenConfig.MSBuildSdksFolderProperty] = "~\\.nuget\\packages",
        };

        _ = repository.ReadWith(run, properties);

        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        probe.Paths.ShouldNotBeEmpty();
        probe.Paths[0].ShouldBe(Path.Combine(home, ".nuget", "packages"));
    }

    [Fact]
    public void OptionOn_SdkTargetsOfThePinnedVersion_IsFollowedWhereItIsImported()
    {
        // Directory.Build.targets imports the SDK's Sdk.targets, which adds a reference to C: the targets file is read too.
        repository.WriteArcade(MSBuildSdkRepository.Version);
        repository.WritePackageFile(MSBuildSdkRepository.Version, "sdk/Sdk.targets", PlainFile(
            "<ItemGroup><ProjectReference Include=\"$(MSBuildProjectDirectory)/../C/C.csproj\" /></ItemGroup>"));
        repository.Solution.WriteText(
            "Directory.Build.targets",
            PlainFile($"<Import Project=\"Sdk.targets\" Sdk=\"{MSBuildSdkRepository.Arcade}\" />"));
        repository.Solution.WriteText("C/C.csproj", SdkProject(string.Empty));

        ProjectReferences references = repository.Read(repository.OptionOn());

        Edges(references).ShouldBeSamePathsAs(["B/B.csproj", "C/C.csproj"]);
    }

    [Fact]
    public void ProjectSdkAttributeWithAVersion_IsReportedWhenOff_AndReadWhenOn()
    {
        // <Project Sdk="Name/Version"> names the version itself; global.json pins nothing.
        repository.Solution.WriteText("global.json", "{}");
        repository.Solution.WriteText("Directory.Build.props", PlainFile(string.Empty));
        repository.WriteArcade(MSBuildSdkRepository.Version);
        repository.Solution.WriteText(
            MSBuildSdkRepository.Project,
            $"<Project Sdk=\"{MSBuildSdkRepository.Arcade}/{MSBuildSdkRepository.Version}\">\n{MSBuildSdkRepository.ReferenceToB}\n</Project>\n");

        ProjectReferences off = repository.Read(properties: null);
        ProjectReferences on = repository.Read(repository.OptionOn());

        Edges(off).ShouldBeEmpty();
        Findings(off, UnresolvedReferenceKind.SdkNotRead).ShouldHaveSingleItem().Include.ShouldBe(MSBuildSdkRepository.Arcade);
        Edges(on).ShouldBeSamePathsAs(["B/B.csproj"]);
    }

    [Fact]
    public void OptionOn_SdkElementWithNameAndVersion_IsRead()
    {
        // <Sdk Name="..." Version="..." /> adds the SDK's implicit imports, as MSBuild does.
        repository.Solution.WriteText("Directory.Build.props", PlainFile(string.Empty));
        repository.WriteArcade(MSBuildSdkRepository.Version);
        repository.Solution.WriteText(MSBuildSdkRepository.Project, "<Project Sdk=\"Microsoft.NET.Sdk\">\n"
            + $"<Sdk Name=\"{MSBuildSdkRepository.Arcade}\" Version=\"{MSBuildSdkRepository.Version}\" />\n"
            + $"{MSBuildSdkRepository.ReferenceToB}\n</Project>\n");

        ProjectReferences on = repository.Read(repository.OptionOn());

        Edges(on).ShouldBeSamePathsAs(["B/B.csproj"]);
    }

    [Fact]
    public void OptionOn_VersionAbsent_SaysTheVersionWasNotFound_AndNothingElseChanges()
    {
        // Scenario 63: another version is in the folder; the pinned one is not.
        repository.WriteArcade("11.0.0-beta.1");

        ProjectReferences off = repository.Read(properties: null);
        ProjectReferences on = repository.Read(repository.OptionOn());

        Edges(on).ShouldBeEmpty();
        UnresolvedReference sdk = Findings(on, UnresolvedReferenceKind.SdkNotRead).ShouldHaveSingleItem();
        sdk.Reason.ShouldContain(MSBuildSdkRepository.Version);
        sdk.Reason.ShouldContain("not found in the package folder");
        on.Unresolved.Where(reference => reference.Kind != UnresolvedReferenceKind.SdkNotRead)
            .ShouldBe(off.Unresolved.Where(reference => reference.Kind != UnresolvedReferenceKind.SdkNotRead));
    }

    [Fact]
    public void OptionOn_PackageIdIsLowercasedAndVersionNormalised_AsNuGetLaysThemOut()
    {
        // NuGet stores Microsoft.DotNet.Arcade.Sdk 2.0 under microsoft.dotnet.arcade.sdk/2.0.0.
        repository.Solution.WriteText("global.json", MSBuildSdkRepository.GlobalJson(MSBuildSdkRepository.Arcade, "2.0"));
        repository.WriteArcade("2.0.0");

        ProjectReferences references = repository.Read(repository.OptionOn());

        Edges(references).ShouldBeSamePathsAs(["B/B.csproj"]);
    }

    [Fact]
    public void OptionOn_NothingInThePackageFolderIsWritten()
    {
        repository.WriteArcade(MSBuildSdkRepository.Version);
        Dictionary<string, DateTime> before = repository.PackageSnapshot();

        repository.Read(repository.OptionOn());

        repository.PackageSnapshot().ShouldBe(before);
    }

    private static int IndexOf(ProjectReferences references, UnresolvedReference reference)
    {
        return references.Unresolved.ToList().IndexOf(reference);
    }
}
