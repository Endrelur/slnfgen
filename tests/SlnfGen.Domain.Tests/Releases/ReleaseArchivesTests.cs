using Shouldly;
using SlnfGen.Domain.Releases;
using SlnfGen.Domain.Results;
using SlnfGen.Domain.Versions;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Domain.Tests.Releases;

/// <summary>
/// Checks the archive names of a release and the platforms they are built for, so that the update can find the archive
/// of its own platform and read its version.
/// </summary>
public sealed class ReleaseArchivesTests
{
    [Theory]
    [InlineData("slnfgen-0.2.0-linux-x64.tar.gz", "0.2.0", "linux-x64")]
    [InlineData("slnfgen-0.2.0-osx-arm64.tar.gz", "0.2.0", "osx-arm64")]
    [InlineData("slnfgen-0.2.0-win-x64.zip", "0.2.0", "win-x64")]
    [InlineData("slnfgen-0.3.0-rc.1-linux-x64.tar.gz", "0.3.0-rc.1", "linux-x64")]
    public void Parse_ReadsTheVersionAndThePlatformFromTheName(string fileName, string version, string rid)
    {
        ReleaseArchive archive = ResultAssertions.ValueOf(ReleaseArchives.Parse(fileName));

        archive.Version.ToString().ShouldBe(version);
        archive.Platform.RuntimeIdentifier.ShouldBe(rid);
        archive.FileName.ShouldBe(fileName);
    }

    [Theory]
    [InlineData("slnfgen-0.2.0-linux-arm64.tar.gz")]
    [InlineData("slnfgen-0.2.0-linux-x64.zip")]
    [InlineData("slnfgen-x.y.z-linux-x64.tar.gz")]
    public void Parse_RejectsANameThatIsNotAReleaseArchiveForAKnownPlatform(string fileName)
    {
        Result<ReleaseArchive> result = ReleaseArchives.Parse(fileName);

        result.IsFailure.ShouldBeTrue(customMessage: fileName);
    }

    [Theory]
    [InlineData("slnfgen-linux-x64.tar.gz")]
    [InlineData("slnfgen-win-x64.zip")]
    [InlineData("slnfgen--linux-x64.tar.gz")]
    public void Parse_RejectsAShortNameAsAnInvalidFeedWithoutThrowing(string fileName)
    {
        Result<ReleaseArchive> result = ReleaseArchives.Parse(fileName);

        ResultAssertions.ErrorOf(result).Code.ShouldBe(ErrorCode.UpdateFeedInvalid);
    }

    [Theory]
    [InlineData("slnfgen-0.2.0-linux-x64.tar.gz", true)]
    [InlineData("slnfgen-0.2.0-win-x64.zip", true)]
    [InlineData("SHA256SUMS", false)]
    [InlineData("install.sh", false)]
    [InlineData("slnfgen-notes.txt", false)]
    public void IsArchiveName_RecognisesOnlyArchiveNames(string fileName, bool expected)
    {
        ReleaseArchives.IsArchiveName(fileName).ShouldBe(expected);
    }

    [Fact]
    public void FileNameFor_UsesTheVersionAndThePlatformExtension()
    {
        SemanticVersion version = ResultAssertions.ValueOf(SemanticVersion.Parse("0.2.0"));
        ReleasePlatform windows = ResultAssertions.ValueOf(ReleasePlatform.Find("win-x64"));
        ReleasePlatform linux = ResultAssertions.ValueOf(ReleasePlatform.Find("linux-x64"));

        ReleaseArchives.FileNameFor(version, windows).ShouldBe("slnfgen-0.2.0-win-x64.zip");
        ReleaseArchives.FileNameFor(version, linux).ShouldBe("slnfgen-0.2.0-linux-x64.tar.gz");
    }

    [Theory]
    [InlineData("linux-x64", "slnfgen")]
    [InlineData("osx-arm64", "slnfgen")]
    [InlineData("win-x64", "slnfgen.exe")]
    public void Find_NamesTheExecutableOfEachPlatform(string rid, string executableName)
    {
        ReleasePlatform platform = ResultAssertions.ValueOf(ReleasePlatform.Find(rid));

        platform.ExecutableName.ShouldBe(executableName);
    }

    [Fact]
    public void Find_RejectsAPlatformWithoutAReleaseBuild()
    {
        ReleasePlatform.Find("linux-arm64").IsFailure.ShouldBeTrue();
    }
}
