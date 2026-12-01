using Shouldly;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using SlnfGen.Infrastructure.Files;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Files;

/// <summary>
/// Checks the size rule of the file check at its exact boundary, with a small limit so that the files stay tiny. A regular
/// file of exactly the limit is read, and a file one byte larger is refused before it is opened.
/// </summary>
public sealed class BoundedFileReaderBoundaryTests : IDisposable
{
    private const long Limit = 1000;

    private static readonly BoundaryFailure Failure = new(ErrorCode.ConfigInvalid, "slnfgen.json", "Config file");

    private readonly TempDirectory directory = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public void ReadBytes_FileOfExactlyTheLimit_ReadsIt()
    {
        string path = WriteFile("exact.bin", Limit);

        byte[] bytes = ResultAssertions.ValueOf(BoundedFileReader.ReadBytes(path, Limit, Failure));

        bytes.Length.ShouldBe((int)Limit);
    }

    [Fact]
    public void ReadBytes_FileOneByteOverTheLimit_IsRefusedWithTheSizeReason()
    {
        string path = WriteFile("over.bin", Limit + 1);

        Error error = ResultAssertions.ErrorOf(BoundedFileReader.ReadBytes(path, Limit, Failure));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain($"is {Limit + 1} bytes, which is larger than");
    }

    [Fact]
    public void ReadText_FileOfExactlyTheLimit_ReadsIt()
    {
        string path = WriteFile("exact.txt", Limit);

        string text = ResultAssertions.ValueOf(BoundedFileReader.ReadText(path, Limit, Failure));

        text.Length.ShouldBe((int)Limit);
    }

    [Fact]
    public void ReadText_FileOneByteOverTheLimit_IsRefusedWithTheSizeReason()
    {
        string path = WriteFile("over.txt", Limit + 1);

        Error error = ResultAssertions.ErrorOf(BoundedFileReader.ReadText(path, Limit, Failure));

        error.Message.ShouldContain($"is {Limit + 1} bytes, which is larger than");
    }

    private string WriteFile(string name, long length)
    {
        string path = directory.PathOf(name);
        File.WriteAllBytes(path, Enumerable.Repeat((byte)'a', (int)length).ToArray());
        return path;
    }
}
