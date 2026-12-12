using Shouldly;
using SlnfGen.Contracts.Files;
using SlnfGen.Domain.Releases;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Releases;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using System.Formats.Tar;
using System.Runtime.Versioning;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Releases;

/// <summary>
/// Checks that the extractor takes only the executable out of a release archive, and refuses every archive whose entries are
/// unsafe, linked, duplicated, or larger than the limits. A refused archive leaves no file in the destination folder.
/// </summary>
public sealed class ArchiveExtractorTests
{
    private const long Mebibyte = 1024L * 1024L;
    private const long RealExecutableLimit = 300 * Mebibyte;
    private static readonly byte[] Executable = ArchiveFixtures.Executable(4096);

    [Fact]
    public void TarGz_ExtractsOnlyTheExecutable_IntoANewFileInTheDestination()
    {
        using var temp = new TempDirectory();
        string archive = Path.Combine(temp.FullPath, "slnfgen-0.2.0-linux-x64.tar.gz");
        ArchiveFixtures.WriteTarGz(
            archive,
            new TarItem("LICENSE", "license"u8.ToArray()),
            new TarItem("README.md", "readme"u8.ToArray()),
            new TarItem("slnfgen", Executable));
        string destination = Path.Combine(temp.FullPath, "install");
        Directory.CreateDirectory(destination);

        using TemporaryFile extracted = ResultAssertions.ValueOf(Extract(archive, "linux-x64", destination));

        File.ReadAllBytes(extracted.Path).ShouldBe(Executable);
        Path.GetDirectoryName(extracted.Path).ShouldBe(destination);
        Directory.GetFiles(destination).ShouldBe([extracted.Path]);
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public void TarGz_ExtractedExecutableIsExecutableOnPosix()
    {
        PlatformSkips.SkipOnWindows("The executable bit of an archive member is a POSIX mode, which Windows does not keep.");

        using var temp = new TempDirectory();
        string archive = WriteTarGz(temp, new TarItem("slnfgen", Executable));

        using TemporaryFile extracted = ResultAssertions.ValueOf(Extract(archive, "linux-x64", temp.FullPath));

        File.GetUnixFileMode(extracted.Path).ShouldBe(
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
            | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
    }

    [Fact]
    public void Zip_ExtractsTheWindowsExecutable()
    {
        using var temp = new TempDirectory();
        string archive = Path.Combine(temp.FullPath, "slnfgen-0.2.0-win-x64.zip");
        ArchiveFixtures.WriteZip(archive, new ZipItem("LICENSE", "license"u8.ToArray()), new ZipItem("slnfgen.exe", Executable));
        string destination = Path.Combine(temp.FullPath, "install");
        Directory.CreateDirectory(destination);

        using TemporaryFile extracted = ResultAssertions.ValueOf(Extract(archive, "win-x64", destination));

        File.ReadAllBytes(extracted.Path).ShouldBe(Executable);
    }

    [Fact]
    public void Dispose_RemovesTheExtractedFile()
    {
        using var temp = new TempDirectory();
        string archive = WriteTarGz(temp, new TarItem("slnfgen", Executable));
        TemporaryFile extracted = ResultAssertions.ValueOf(Extract(archive, "linux-x64", temp.FullPath));

        extracted.Dispose();

        File.Exists(extracted.Path).ShouldBeFalse();
    }

    [Fact]
    public void TarGz_WithoutTheExecutable_IsArchiveInvalid()
    {
        using var temp = new TempDirectory();
        string archive = WriteTarGz(temp, new TarItem("LICENSE", "license"u8.ToArray()));

        AssertRefused(temp, archive, "linux-x64", ErrorCode.UpdateArchiveInvalid, "has no slnfgen file");
    }

    [Fact]
    public void TarGz_WithTwoExecutables_IsArchiveInvalid()
    {
        using var temp = new TempDirectory();
        string archive = WriteTarGz(temp, new TarItem("slnfgen", Executable), new TarItem("slnfgen", Executable));

        AssertRefused(temp, archive, "linux-x64", ErrorCode.UpdateArchiveInvalid, "more than one slnfgen file");
    }

    [Fact]
    public void Zip_WithTwoExecutables_IsRefusedInsteadOfTakingTheLast()
    {
        using var temp = new TempDirectory();
        string archive = Path.Combine(temp.FullPath, "slnfgen-0.2.0-win-x64.zip");
        ArchiveFixtures.WriteZip(archive, new ZipItem("slnfgen.exe", Executable), new ZipItem("slnfgen.exe", Executable));

        AssertRefused(temp, archive, "win-x64", ErrorCode.UpdateArchiveInvalid, "more than one slnfgen.exe file");
    }

    [Theory]
    [InlineData("../slnfgen")]
    [InlineData("../../etc/slnfgen")]
    [InlineData("/usr/local/bin/slnfgen")]
    [InlineData("bin/../../slnfgen")]
    public void TarGz_WithAnUnsafePath_IsRefusedAndNothingIsWritten(string unsafeName)
    {
        using var temp = new TempDirectory();
        string archive = WriteTarGz(temp, new TarItem(unsafeName, Executable), new TarItem("slnfgen", Executable));

        AssertRefused(temp, archive, "linux-x64", ErrorCode.UpdateArchiveInvalid, "unsafe path");
    }

    [Theory]
    [InlineData("LICENSE")]
    [InlineData("slnfgen")]
    public void TarGz_WithASymbolicLink_IsRefused(string linkName)
    {
        using var temp = new TempDirectory();
        string archive = WriteTarGz(
            temp,
            new TarItem(linkName, Type: TarEntryType.SymbolicLink, LinkName: "/etc/passwd"),
            new TarItem("slnfgen", Executable));

        AssertRefused(temp, archive, "linux-x64", ErrorCode.UpdateArchiveInvalid, "contains a link");
    }

    [Fact]
    public void TarGz_WithAHardLink_IsRefused()
    {
        using var temp = new TempDirectory();
        string archive = WriteTarGz(
            temp,
            new TarItem("slnfgen", Type: TarEntryType.HardLink, LinkName: "/etc/passwd"));

        AssertRefused(temp, archive, "linux-x64", ErrorCode.UpdateArchiveInvalid, "contains a link");
    }

    [Fact]
    public void TarGz_WithADirectoryNamedLikeTheExecutable_IsRefusedAsMissing()
    {
        using var temp = new TempDirectory();
        string archive = WriteTarGz(temp, new TarItem("slnfgen", Type: TarEntryType.Directory));

        AssertRefused(temp, archive, "linux-x64", ErrorCode.UpdateArchiveInvalid, "has no slnfgen file");
    }

    [Fact]
    public void Zip_WithADirectoryNamedLikeTheExecutable_IsRefusedAsMissing()
    {
        using var temp = new TempDirectory();
        string archive = Path.Combine(temp.FullPath, "slnfgen-0.2.0-win-x64.zip");
        ArchiveFixtures.WriteZip(archive, new ZipItem("slnfgen.exe/", Array.Empty<byte>()));

        AssertRefused(temp, archive, "win-x64", ErrorCode.UpdateArchiveInvalid, "has no slnfgen.exe file");
    }

    [Theory]
    [InlineData("LICENSE")]
    [InlineData("slnfgen.exe")]
    public void Zip_WithASymbolicLink_IsRefused(string linkName)
    {
        using var temp = new TempDirectory();
        string archive = Path.Combine(temp.FullPath, "slnfgen-0.2.0-win-x64.zip");
        const int unixSymbolicLinkMode = 0xA1FF << 16;
        ArchiveFixtures.WriteZip(archive, new ZipItem(linkName, "/etc/passwd"u8.ToArray(), unixSymbolicLinkMode));

        AssertRefused(temp, archive, "win-x64", ErrorCode.UpdateArchiveInvalid, "contains a link");
    }

    [Theory]
    [InlineData("../slnfgen.exe")]
    [InlineData("..\\slnfgen.exe")]
    [InlineData("\\server\\slnfgen.exe")]
    public void Zip_WithAnUnsafePath_IsRefusedAndNothingIsWritten(string unsafeName)
    {
        using var temp = new TempDirectory();
        string archive = Path.Combine(temp.FullPath, "slnfgen-0.2.0-win-x64.zip");
        ArchiveFixtures.WriteZip(archive, new ZipItem(unsafeName, Executable), new ZipItem("slnfgen.exe", Executable));

        AssertRefused(temp, archive, "win-x64", ErrorCode.UpdateArchiveInvalid, "unsafe path");
    }

    [Fact]
    public void Zip_OnlyAnExecutableWithTheExactNameCounts()
    {
        using var temp = new TempDirectory();
        string archive = Path.Combine(temp.FullPath, "slnfgen-0.2.0-win-x64.zip");
        ArchiveFixtures.WriteZip(archive, new ZipItem("bin/slnfgen.exe", Executable));

        AssertRefused(temp, archive, "win-x64", ErrorCode.UpdateArchiveInvalid, "has no slnfgen.exe file");
    }

    [Fact]
    public void TarGz_ExecutableLargerThanTheLimit_IsRefusedAndTheFileIsRemoved()
    {
        using var temp = new TempDirectory();
        string archive = WriteTarGz(temp, new TarItem("slnfgen", ArchiveFixtures.Executable(5000)));

        Error error = ResultAssertions.ErrorOf(Extract(archive, "linux-x64", temp.FullPath, maxBytes: 1000));

        error.Code.ShouldBe(ErrorCode.UpdateArchiveInvalid);
        error.Message.ShouldContain("larger than the");
        Directory.GetFiles(temp.FullPath, "*.tar.gz").Length.ShouldBe(1);
        Directory.GetFiles(temp.FullPath).Length.ShouldBe(1);
    }

    [Fact]
    public void Zip_ExecutableLargerThanTheLimit_IsRefused()
    {
        using var temp = new TempDirectory();
        string archive = Path.Combine(temp.FullPath, "slnfgen-0.2.0-win-x64.zip");
        ArchiveFixtures.WriteZip(archive, new ZipItem("slnfgen.exe", ArchiveFixtures.Executable(5000)));

        Error error = ResultAssertions.ErrorOf(Extract(archive, "win-x64", temp.FullPath, maxBytes: 1000));

        error.Code.ShouldBe(ErrorCode.UpdateArchiveInvalid);
        error.Message.ShouldContain("larger than the");
        Directory.GetFiles(temp.FullPath).Length.ShouldBe(1);
    }

    [Fact]
    public void TarGz_WithMoreDataThanTheBudget_IsRefusedEvenWhenTheExecutableIsSmall()
    {
        using var temp = new TempDirectory();
        byte[] bulk = new byte[30 * Mebibyte];
        string archive = WriteTarGz(
            temp,
            new TarItem("README.md", bulk),
            new TarItem("slnfgen", Executable));

        Error error = ResultAssertions.ErrorOf(Extract(archive, "linux-x64", temp.FullPath, maxBytes: 1000));

        // The budget ends the stream early, and the tar reader then fails on the cut entry. The failure is refused with
        // the same code, and the message says the file could not be read. It does not name the budget.
        error.Code.ShouldBe(ErrorCode.UpdateArchiveInvalid);
        error.Message.ShouldContain("could not be accessed");
    }

    [Fact]
    public void Zip_ExecutableAtTheRealLimitPlusOneByte_IsRefused()
    {
        using var temp = new TempDirectory();
        string archive = Path.Combine(temp.FullPath, "slnfgen-0.2.0-win-x64.zip");
        WriteSparseZip(archive, RealExecutableLimit + 1);

        Error error = ResultAssertions.ErrorOf(Extract(archive, "win-x64", temp.FullPath, RealExecutableLimit));

        error.Code.ShouldBe(ErrorCode.UpdateArchiveInvalid);
        error.Message.ShouldContain("larger than the");
        Directory.GetFiles(temp.FullPath).Length.ShouldBe(1);
    }

    [Fact]
    public void TarGz_WithAnEmptyExecutable_IsRefusedWithAClearMessage()
    {
        using var temp = new TempDirectory();
        string archive = WriteTarGz(temp, new TarItem("slnfgen", Array.Empty<byte>()));

        Error error = ResultAssertions.ErrorOf(Extract(archive, "linux-x64", temp.FullPath));

        error.Code.ShouldBe(ErrorCode.UpdateArchiveInvalid);
        error.Message.ShouldContain("the executable in the archive is empty");
        Directory.GetFiles(temp.FullPath).ShouldBe([archive]);
    }

    [Fact]
    public void Zip_WithAnEmptyExecutable_IsRefusedWithAClearMessage()
    {
        using var temp = new TempDirectory();
        string archive = Path.Combine(temp.FullPath, "slnfgen-0.2.0-win-x64.zip");
        ArchiveFixtures.WriteZip(archive, new ZipItem("slnfgen.exe", Array.Empty<byte>()));

        Error error = ResultAssertions.ErrorOf(Extract(archive, "win-x64", temp.FullPath));

        error.Code.ShouldBe(ErrorCode.UpdateArchiveInvalid);
        error.Message.ShouldContain("the executable in the archive is empty");
        Directory.GetFiles(temp.FullPath).ShouldBe([archive]);
    }

    [Fact]
    public void TarGz_ThatIsNotGzip_IsArchiveInvalid()
    {
        using var temp = new TempDirectory();
        string archive = Path.Combine(temp.FullPath, "slnfgen-0.2.0-linux-x64.tar.gz");
        File.WriteAllText(archive, "this is not an archive");

        AssertRefused(temp, archive, "linux-x64", ErrorCode.UpdateArchiveInvalid, "is not a valid archive");
    }

    private static string WriteTarGz(TempDirectory temp, params TarItem[] items)
    {
        string archive = Path.Combine(temp.FullPath, "slnfgen-0.2.0-linux-x64.tar.gz");
        ArchiveFixtures.WriteTarGz(archive, items);
        return archive;
    }

    private static void WriteSparseZip(string path, long executableBytes)
    {
        using FileStream file = File.Create(path);
        using var zip = new System.IO.Compression.ZipArchive(file, System.IO.Compression.ZipArchiveMode.Create);
        System.IO.Compression.ZipArchiveEntry entry = zip.CreateEntry("slnfgen.exe", System.IO.Compression.CompressionLevel.Fastest);
        using Stream stream = entry.Open();
        byte[] block = new byte[1024 * 1024];
        long written = 0;
        while (written < executableBytes)
        {
            int count = (int)Math.Min(block.Length, executableBytes - written);
            stream.Write(block, 0, count);
            written += count;
        }
    }

    private static Result<TemporaryFile> Extract(string archive, string rid, string destination, long? maxBytes = null)
    {
        ReleasePlatform platform = ResultAssertions.ValueOf(ReleasePlatform.Find(rid));
        return new ArchiveExtractor().ExtractExecutable(archive, platform, destination, maxBytes ?? RealExecutableLimit);
    }

    private static void AssertRefused(TempDirectory temp, string archive, string rid, ErrorCode code, string messageFragment)
    {
        Error error = ResultAssertions.ErrorOf(Extract(archive, rid, temp.FullPath));

        error.Code.ShouldBe(code);
        error.Message.ShouldContain(messageFragment);
        Directory.GetFiles(temp.FullPath).ShouldBe([archive]);
    }
}
