using Shouldly;
using SlnfGen.Application.Update;
using SlnfGen.Domain.Results;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Update;

/// <summary>
/// Checks how the SHA256SUMS text of a release is read: one digest and one file name per line, in the sha256sum format.
/// </summary>
public sealed class ReleaseChecksumsTests
{
    private const string Digest = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    [Fact]
    public void Parse_ReadsTheDigestAndTheNameOfEachLine()
    {
        string text = $"{Digest}  slnfgen-0.2.0-linux-x64.tar.gz\n{Digest}  slnfgen-0.2.0-win-x64.zip\n";

        IReadOnlyList<ChecksumEntry> entries = ResultAssertions.ValueOf(ReleaseChecksums.Parse(text));

        entries.Select(entry => entry.FileName).ShouldBe(["slnfgen-0.2.0-linux-x64.tar.gz", "slnfgen-0.2.0-win-x64.zip"]);
        entries[0].Sha256Hex.ShouldBe(Digest);
    }

    // A file written on Windows ends its lines with CR and LF. The CR is not part of the name.
    [Fact]
    public void Parse_AcceptsCrLfLineEndingsAndKeepsTheCarriageReturnOutOfTheName()
    {
        string text = $"{Digest}  a.zip\r\n{Digest}  b.zip\r\n";

        IReadOnlyList<ChecksumEntry> entries = ResultAssertions.ValueOf(ReleaseChecksums.Parse(text));

        entries.Select(entry => entry.FileName).ShouldBe(["a.zip", "b.zip"]);
    }

    [Fact]
    public void Parse_AcceptsTheBinaryModeMarkerOfSha256sum()
    {
        string text = $"{Digest} *slnfgen-0.2.0-linux-x64.tar.gz\n";

        ResultAssertions.ValueOf(ReleaseChecksums.Parse(text))[0].FileName.ShouldBe("slnfgen-0.2.0-linux-x64.tar.gz");
    }

    [Fact]
    public void Parse_KeepsTheDigestAsWritten()
    {
        string upper = Digest.ToUpperInvariant();

        ResultAssertions.ValueOf(ReleaseChecksums.Parse($"{upper}  a.zip\n"))[0].Sha256Hex.ShouldBe(upper);
    }

    [Fact]
    public void Parse_IgnoresBlankLines()
    {
        string text = $"\n{Digest}  a.zip\r\n\n";

        ResultAssertions.ValueOf(ReleaseChecksums.Parse(text)).Count.ShouldBe(1);
    }

    [Theory]
    [InlineData("0123  slnfgen-0.2.0-linux-x64.tar.gz")]
    [InlineData("zz23456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef  a.zip")]
    [InlineData("nodigestatall")]
    public void Parse_RejectsAMalformedLineAsAnInvalidFeed(string line)
    {
        Result<IReadOnlyList<ChecksumEntry>> result = ReleaseChecksums.Parse(line + "\n");

        Error error = ResultAssertions.ErrorOf(result);
        error.Code.ShouldBe(ErrorCode.UpdateFeedInvalid);
        error.Message.ShouldBe("SHA256SUMS line 1 is not in the sha256sum format: a digest, two spaces and a file name.");
    }

    [Fact]
    public void Parse_RejectsAnEmptyListWithItsOwnMessage()
    {
        Error error = ResultAssertions.ErrorOf(ReleaseChecksums.Parse("\n  \n"));

        error.Code.ShouldBe(ErrorCode.UpdateFeedInvalid);
        error.Message.ShouldBe("SHA256SUMS lists no files.");
    }

    // The separator is exactly two spaces, or a space and an asterisk. One space or a tab is not the sha256sum format.
    [Fact]
    public void Parse_RefusesOneSpaceBetweenTheDigestAndTheName()
    {
        Error error = ResultAssertions.ErrorOf(ReleaseChecksums.Parse($"{Digest} a.zip\n"));

        error.Code.ShouldBe(ErrorCode.UpdateFeedInvalid);
        error.Message.ShouldContain("line 1 is not in the sha256sum format");
    }

    [Fact]
    public void Parse_RefusesATabBetweenTheDigestAndTheName()
    {
        Error error = ResultAssertions.ErrorOf(ReleaseChecksums.Parse($"{Digest}\ta.zip\n"));

        error.Code.ShouldBe(ErrorCode.UpdateFeedInvalid);
        error.Message.ShouldContain("line 1 is not in the sha256sum format");
    }

    [Theory]
    [InlineData("a/slnfgen-0.2.0-linux-x64.tar.gz")]
    [InlineData("a\\slnfgen-0.2.0-win-x64.zip")]
    [InlineData("../slnfgen-0.2.0-linux-x64.tar.gz")]
    [InlineData("..\\slnfgen-0.2.0-win-x64.zip")]
    public void Parse_RefusesAFileNameWithAFolderPartAsAMalformedLine(string fileName)
    {
        string text = $"{Digest}  {fileName}\n";

        Error error = ResultAssertions.ErrorOf(ReleaseChecksums.Parse(text));
        error.Code.ShouldBe(ErrorCode.UpdateFeedInvalid);
        error.Message.ShouldContain("line 1 is not in the sha256sum format");
    }

    [Fact]
    public void Parse_RejectsAFileWithTheSameNameTwice()
    {
        string text = $"{Digest}  a.zip\n{Digest}  a.zip\n";

        Error error = ResultAssertions.ErrorOf(ReleaseChecksums.Parse(text));
        error.Code.ShouldBe(ErrorCode.UpdateFeedInvalid);
        error.Message.ShouldBe("SHA256SUMS lists a file twice.");
    }
}
