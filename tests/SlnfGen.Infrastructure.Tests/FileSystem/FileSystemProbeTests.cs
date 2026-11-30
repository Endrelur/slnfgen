using Shouldly;
using SlnfGen.Infrastructure.FileSystem;
using SlnfGen.Infrastructure.Tests.Support;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.FileSystem;

/// <summary>
/// Checks the file system probe against real folders, including a folder the user cannot write to.
/// </summary>
public sealed class FileSystemProbeTests : IDisposable
{
    private readonly TempDirectory directory = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public void FileExists_ExistingFile_ReturnsTrueAndMissingFileReturnsFalse()
    {
        string existing = directory.WriteText("present.txt", "x");

        FileSystemProbe probe = new();

        probe.FileExists(existing).ShouldBeTrue();
        probe.FileExists(directory.PathOf("absent.txt")).ShouldBeFalse();
    }

    [Fact]
    public void DirectoryExists_ExistingFolderReturnsTrueAndAFileReturnsFalse()
    {
        string file = directory.WriteText("present.txt", "x");

        FileSystemProbe probe = new();

        probe.DirectoryExists(directory.FullPath).ShouldBeTrue();
        probe.DirectoryExists(file).ShouldBeFalse();
    }

    [Fact]
    public void CanWriteToDirectory_WritableFolder_ReturnsTrueAndLeavesNoProbeFile()
    {
        FileSystemProbe probe = new();

        probe.CanWriteToDirectory(directory.FullPath).ShouldBeTrue();

        Directory.GetFileSystemEntries(directory.FullPath).ShouldBeEmpty();
    }

    [Fact]
    public void CanWriteToDirectory_MissingFolder_ReturnsFalse()
    {
        FileSystemProbe probe = new();

        probe.CanWriteToDirectory(directory.PathOf("absent")).ShouldBeFalse();
    }

    [Fact]
    public void CanWriteToDirectory_ReadOnlyFolder_ReturnsFalse()
    {
        if (!OperatingSystem.IsLinux())
        {
            Assert.Skip("Read-only folders are tested with Linux permission bits.");
            return;
        }

        string readOnly = directory.PathOf("read-only");
        Directory.CreateDirectory(readOnly);
        File.SetUnixFileMode(readOnly, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            FileSystemProbe probe = new();
            if (probe.CanWriteToDirectory(readOnly))
            {
                Assert.Skip("The test process can write to a read-only folder, so it is probably running as root.");
            }

            probe.CanWriteToDirectory(readOnly).ShouldBeFalse();
        }
        finally
        {
            File.SetUnixFileMode(readOnly, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    [Fact]
    public void FindSolutionFiles_ReturnsSolutionFilesDirectlyInTheFolderSorted()
    {
        directory.WriteText("b.slnx", string.Empty);
        directory.WriteText("a.sln", string.Empty);
        directory.WriteText("e.SLN", string.Empty);
        directory.WriteText("c.txt", string.Empty);
        directory.WriteText("nested/d.sln", string.Empty);

        IReadOnlyList<string> found = new FileSystemProbe().FindSolutionFiles(directory.FullPath);

        found.ShouldBe([
            directory.PathOf("a.sln"),
            directory.PathOf("b.slnx"),
            directory.PathOf("e.SLN"),
        ]);
    }

    [Fact]
    public void FindSolutionFiles_MissingFolder_ReturnsEmpty()
    {
        IReadOnlyList<string> found = new FileSystemProbe().FindSolutionFiles(directory.PathOf("absent"));

        found.ShouldBeEmpty();
    }
}
