using Shouldly;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using SlnfGen.Infrastructure.Files;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Files;

/// <summary>
/// Checks that the size limit holds while a file is read, not only when it is probed. A file can grow after the probe, so
/// the read itself must stop at the limit plus one byte and report the size error. The stream is a fake, so that the test
/// needs no large file.
/// </summary>
public sealed class BoundedReadLimitTests
{
    private const long Limit = 1000;
    private const string ConfigPath = "/work/slnfgen.json";

    private static readonly BoundaryFailure Failure = new(ErrorCode.ConfigInvalid, ConfigPath, "Config file");

    [Theory]
    [InlineData(0)]
    [InlineData(999)]
    [InlineData(1000)]
    public void ReadWithin_TextAtOrBelowTheLimit_Succeeds(int length)
    {
        using MemoryStream source = new(new byte[length]);

        Result<string> result = BoundedFileReader.ReadWithin(source, Limit, Failure, BoundedFileReader.ReadAllText);

        ResultAssertions.ValueOf(result).Length.ShouldBe(length);
    }

    [Theory]
    [InlineData(1001)]
    [InlineData(5000)]
    public void ReadWithin_TextLargerThanTheLimit_FailsNamingThePathAndTheLimit(int length)
    {
        using MemoryStream source = new(new byte[length]);

        Result<string> result = BoundedFileReader.ReadWithin(source, Limit, Failure, BoundedFileReader.ReadAllText);

        AssertSizeFailure(ResultAssertions.ErrorOf(result));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(999)]
    [InlineData(1000)]
    public void ReadWithin_BytesAtOrBelowTheLimit_Succeeds(int length)
    {
        using MemoryStream source = new(new byte[length]);

        Result<byte[]> result = BoundedFileReader.ReadWithin(source, Limit, Failure, BoundedFileReader.ReadAllBytes);

        ResultAssertions.ValueOf(result).Length.ShouldBe(length);
    }

    [Theory]
    [InlineData(1001)]
    [InlineData(5000)]
    public void ReadWithin_BytesLargerThanTheLimit_FailsNamingThePathAndTheLimit(int length)
    {
        using MemoryStream source = new(new byte[length]);

        Result<byte[]> result = BoundedFileReader.ReadWithin(source, Limit, Failure, BoundedFileReader.ReadAllBytes);

        AssertSizeFailure(ResultAssertions.ErrorOf(result));
    }

    [Fact]
    public void ReadWithin_EndlessGrowingStream_StopsAtTheLimitPlusOneByte()
    {
        using CountingStream source = new(producesBytes: Limit * 100);

        Result<string> result = BoundedFileReader.ReadWithin(source, Limit, Failure, BoundedFileReader.ReadAllText);

        AssertSizeFailure(ResultAssertions.ErrorOf(result));
        source.BytesProduced.ShouldBeLessThanOrEqualTo(Limit + 1);
    }

    private static void AssertSizeFailure(Error error)
    {
        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain(ConfigPath);
        error.Message.ShouldContain("(1000 bytes)");
    }

    /// <summary>
    /// A stream that yields a fixed number of bytes and counts them, so that the test can see how far a read went.
    /// </summary>
    private sealed class CountingStream(long producesBytes) : Stream
    {
        private long remaining = producesBytes;

        public long BytesProduced
        {
            get; private set;
        }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override long Position
        {
            get
            {
                throw new NotSupportedException();
            }

            set
            {
                throw new NotSupportedException();
            }
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            int produced = (int)Math.Min(count, remaining);
            Array.Fill(buffer, (byte)'a', offset, produced);
            remaining -= produced;
            BytesProduced += produced;
            return produced;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }
    }
}
