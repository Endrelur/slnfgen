using Shouldly;
using SlnfGen.Application.Update;
using SlnfGen.Domain.Releases;
using SlnfGen.Domain.Results;
using SlnfGen.Domain.Versions;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Update;

/// <summary>
/// Checks which release the checksum list describes: the archives of every platform must agree on one version, and the
/// archive of the running platform must be listed.
/// </summary>
public sealed class ReleaseSelectorTests
{
    private const string Digest = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    private static ReleasePlatform Linux => ResultAssertions.ValueOf(ReleasePlatform.Find("linux-x64"));

    [Fact]
    public void Select_ChoosesTheVersionAndTheArchiveOfThePlatform()
    {
        IReadOnlyList<ChecksumEntry> entries = Entries(
            "slnfgen-0.2.0-linux-x64.tar.gz",
            "slnfgen-0.2.0-win-x64.zip",
            "slnfgen-0.2.0-osx-arm64.tar.gz");

        SelectedRelease selected = ResultAssertions.ValueOf(ReleaseSelector.Select(entries, Linux, requested: null));

        selected.Version.ToString().ShouldBe("0.2.0");
        selected.Archive.FileName.ShouldBe("slnfgen-0.2.0-linux-x64.tar.gz");
    }

    [Fact]
    public void Select_IgnoresEntriesThatAreNotArchives()
    {
        IReadOnlyList<ChecksumEntry> entries = Entries("install.sh", "slnfgen-0.2.0-linux-x64.tar.gz");

        ResultAssertions.ValueOf(ReleaseSelector.Select(entries, Linux, requested: null)).Version.ToString().ShouldBe("0.2.0");
    }

    [Fact]
    public void Select_FailsWhenThePlatformHasNoArchive()
    {
        IReadOnlyList<ChecksumEntry> entries = Entries("slnfgen-0.2.0-win-x64.zip");

        ResultAssertions.ErrorOf(ReleaseSelector.Select(entries, Linux, requested: null)).Code
            .ShouldBe(ErrorCode.UpdateAssetMissing);
    }

    [Fact]
    public void Select_FailsWhenTheArchivesDisagreeOnTheVersion()
    {
        IReadOnlyList<ChecksumEntry> entries = Entries("slnfgen-0.2.0-linux-x64.tar.gz", "slnfgen-0.3.0-win-x64.zip");

        ResultAssertions.ErrorOf(ReleaseSelector.Select(entries, Linux, requested: null)).Code
            .ShouldBe(ErrorCode.UpdateFeedInvalid);
    }

    [Fact]
    public void Select_FailsWhenAnArchiveNameIsNotForAKnownPlatform()
    {
        IReadOnlyList<ChecksumEntry> entries = Entries("slnfgen-0.2.0-linux-x64.tar.gz", "slnfgen-0.2.0-linux-arm64.tar.gz");

        ResultAssertions.ErrorOf(ReleaseSelector.Select(entries, Linux, requested: null)).Code
            .ShouldBe(ErrorCode.UpdateFeedInvalid);
    }

    [Fact]
    public void Select_FailsWhenTheSameArchiveIsListedTwice()
    {
        IReadOnlyList<ChecksumEntry> entries = Entries("slnfgen-0.2.0-linux-x64.tar.gz", "slnfgen-0.2.0-linux-x64.tar.gz");

        ResultAssertions.ErrorOf(ReleaseSelector.Select(entries, Linux, requested: null)).Code
            .ShouldBe(ErrorCode.UpdateFeedInvalid);
    }

    [Fact]
    public void Select_FailsWhenTheLatestReleaseIsAPreRelease()
    {
        IReadOnlyList<ChecksumEntry> entries = Entries("slnfgen-0.3.0-rc.1-linux-x64.tar.gz");

        ResultAssertions.ErrorOf(ReleaseSelector.Select(entries, Linux, requested: null)).Code
            .ShouldBe(ErrorCode.UpdateFeedInvalid);
    }

    [Fact]
    public void Select_AcceptsAPreReleaseWhenItWasRequested()
    {
        IReadOnlyList<ChecksumEntry> entries = Entries("slnfgen-0.3.0-rc.1-linux-x64.tar.gz");
        SemanticVersion requested = ResultAssertions.ValueOf(SemanticVersion.Parse("0.3.0-rc.1"));

        ResultAssertions.ValueOf(ReleaseSelector.Select(entries, Linux, requested)).Version.ToString().ShouldBe("0.3.0-rc.1");
    }

    [Fact]
    public void Select_FailsWhenTheRequestedVersionListsAnotherVersion()
    {
        IReadOnlyList<ChecksumEntry> entries = Entries("slnfgen-0.2.0-linux-x64.tar.gz");
        SemanticVersion requested = ResultAssertions.ValueOf(SemanticVersion.Parse("0.3.0"));

        ResultAssertions.ErrorOf(ReleaseSelector.Select(entries, Linux, requested)).Code.ShouldBe(ErrorCode.UpdateFeedInvalid);
    }

    [Fact]
    public void Select_FailsWhenTheRequestedVersionIsLowerThanTheListedOne()
    {
        IReadOnlyList<ChecksumEntry> entries = Entries("slnfgen-0.2.0-linux-x64.tar.gz");
        SemanticVersion requested = ResultAssertions.ValueOf(SemanticVersion.Parse("0.1.0"));

        ResultAssertions.ErrorOf(ReleaseSelector.Select(entries, Linux, requested)).Code.ShouldBe(ErrorCode.UpdateFeedInvalid);
    }

    [Fact]
    public void Select_FailsWhenTheRequestedVersionHasNoArchiveForThePlatform()
    {
        IReadOnlyList<ChecksumEntry> entries = Entries("slnfgen-0.3.0-win-x64.zip");
        SemanticVersion requested = ResultAssertions.ValueOf(SemanticVersion.Parse("0.3.0"));

        ResultAssertions.ErrorOf(ReleaseSelector.Select(entries, Linux, requested)).Code.ShouldBe(ErrorCode.UpdateAssetMissing);
    }

    [Theory]
    [InlineData("slnfgen-linux-x64.tar.gz")]
    [InlineData("slnfgen-linux-x64.tar.gz.zip")]
    public void Select_FailsWithAnInvalidFeedWhenTheArchiveNameIsTooShort(string fileName)
    {
        IReadOnlyList<ChecksumEntry> entries = Entries(fileName);

        ResultAssertions.ErrorOf(ReleaseSelector.Select(entries, Linux, requested: null)).Code
            .ShouldBe(ErrorCode.UpdateFeedInvalid);
    }

    private static List<ChecksumEntry> Entries(params string[] fileNames)
    {
        return fileNames.Select(fileName => new ChecksumEntry(FileName: fileName, Sha256Hex: Digest)).ToList();
    }
}
