using Shouldly;
using SlnfGen.Application.Solutions;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using Xunit;

namespace SlnfGen.Application.Tests.Solutions;

/// <summary>
/// Checks GEN009 (accuracy-gaps T8, scenarios 61 and 63): one warning per SDK and version in a solution, naming the undefined
/// properties that the projects read after the SDK's import, and the internal property that carries the package folder.
/// </summary>
public sealed class SdkFindingTests
{
    private const string Arcade = "Microsoft.DotNet.Arcade.Sdk";
    private const string OffReason = "12.0.0-beta.1 is not read: the msbuildSdks option is off";

    [Fact]
    public void SdkNotRead_IsGen009Warning_NamingTheSdkVersionReasonAndProperties()
    {
        UnresolvedReference reference = new(Include: Arcade, Reason: OffReason, Kind: UnresolvedReferenceKind.SdkNotRead);

        Finding finding = SolutionFindings.SdkNotRead(reference, ["NetCurrent", "NetMinimum"], []);

        finding.Id.ShouldBe("GEN009");
        finding.Severity.ShouldBe(Severity.Warning);
        finding.Message.ShouldBe(
            $"SDK '{Arcade}' {OffReason}; the undefined properties read after its import count as empty: NetCurrent, NetMinimum.");
        finding.Hint.ShouldNotBeNull().ShouldContain("msbuildSdks");
        finding.Details.ShouldBe(["NetCurrent", "NetMinimum"]);
    }

    [Fact]
    public void SdkNotRead_WithoutProperties_SaysSo()
    {
        UnresolvedReference reference = new(Include: Arcade, Reason: OffReason, Kind: UnresolvedReferenceKind.SdkNotRead);

        Finding finding = SolutionFindings.SdkNotRead(reference, [], []);

        finding.Message.ShouldBe($"SDK '{Arcade}' {OffReason}.");
    }

    [Fact]
    public void Aggregator_OneFindingPerSdkAndVersion_WithTheNamesReadAfterItInEachProject()
    {
        // Project 1 reads Before before the SDK's import and NetCurrent after it; project 2 reports the SDK twice (Sdk.props and
        // Sdk.targets) and reads NetMinimum after it. Project 3 reads NetPrevious but does not import the SDK.
        UnresolvedReference sdk = new(Include: Arcade, Reason: OffReason, Kind: UnresolvedReferenceKind.SdkNotRead);
        SdkFindingAggregator aggregator = new();
        aggregator.BeginProject(ProjectPath.From("src/A/A.csproj"));
        aggregator.Add(Undefined("Before"));
        aggregator.Add(sdk);
        aggregator.Add(Undefined("NetCurrent"));
        aggregator.BeginProject(ProjectPath.From("src/A/A.csproj"));
        aggregator.Add(sdk);
        aggregator.Add(Undefined("NetMinimum"));
        aggregator.Add(new UnresolvedReference(Include: Arcade, Reason: OffReason, Kind: UnresolvedReferenceKind.SdkNotRead));
        aggregator.BeginProject(ProjectPath.From("src/A/A.csproj"));
        aggregator.Add(Undefined("NetPrevious"));
        List<Finding> findings = [];

        aggregator.AddFindings(findings);

        Finding finding = findings.ShouldHaveSingleItem();
        finding.Details.ShouldBe(["NetCurrent", "NetMinimum"]);
    }

    [Fact]
    public void Aggregator_TwoVersionsOrReasons_AreTwoFindings()
    {
        SdkFindingAggregator aggregator = new();
        aggregator.BeginProject(ProjectPath.From("src/A/A.csproj"));
        aggregator.Add(new UnresolvedReference(Include: Arcade, Reason: OffReason, Kind: UnresolvedReferenceKind.SdkNotRead));
        aggregator.Add(new UnresolvedReference(Include: "Microsoft.Build.Traversal", Reason: "3.4.0 is not read: x", Kind: UnresolvedReferenceKind.SdkNotRead));
        List<Finding> findings = [];

        aggregator.AddFindings(findings);

        findings.Count.ShouldBe(2);
    }

    [Fact]
    public void ResolvedProperties_OptionOn_CarryTheFolderResolvedAgainstTheConfigFolder()
    {
        string configDirectory = Path.Combine(Path.GetTempPath(), "cfg");
        SlnfGenConfig config = Config(configDirectory, new MSBuildSdksOption(Read: true, PackageFolder: "pkgs"));

        IReadOnlyDictionary<string, string> properties = new ConfigPathResolver(config).ResolvedProperties;

        properties[SlnfGenConfig.MSBuildSdksFolderProperty].ShouldBe(Path.Combine(configDirectory, "pkgs").Replace('\\', '/'));
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("~/pk", "~/pk")]
    public void ResolvedProperties_OptionOn_KeepTheHomeFolderForTheReader(string? folder, string expected)
    {
        SlnfGenConfig config = Config(Path.GetTempPath(), new MSBuildSdksOption(Read: true, PackageFolder: folder));

        new ConfigPathResolver(config).ResolvedProperties[SlnfGenConfig.MSBuildSdksFolderProperty].ShouldBe(expected);
    }

    [Fact]
    public void ResolvedProperties_OptionOffOrAbsent_AddNothing()
    {
        new ConfigPathResolver(Config(Path.GetTempPath(), new MSBuildSdksOption(Read: false, PackageFolder: "pkgs")))
            .ResolvedProperties.ShouldNotContainKey(SlnfGenConfig.MSBuildSdksFolderProperty);
        new ConfigPathResolver(Config(Path.GetTempPath(), option: null))
            .ResolvedProperties.ShouldNotContainKey(SlnfGenConfig.MSBuildSdksFolderProperty);
    }

    private static SlnfGenConfig Config(string directory, MSBuildSdksOption? option)
    {
        return new SlnfGenConfig(
            ConfigDirectory: directory,
            Solution: "App.sln",
            Properties: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            Filters: [],
            MSBuildSdks: option);
    }

    private static UnresolvedReference Undefined(string name)
    {
        return new UnresolvedReference(Include: name, Reason: "is not defined", Kind: UnresolvedReferenceKind.UndefinedPropertyEmpty);
    }
}
