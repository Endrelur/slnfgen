using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace SlnfGen.Infrastructure.Files;

/// <summary>
/// Asks the operating system what a path names, before the path is opened. On Linux the kernel is asked with statx,
/// which follows symbolic links and reports the file type. On Windows the file attributes tell a folder from a file.
/// </summary>
internal static class FileShapeProbe
{
    private const int AtFdCwd = -100;
    private const uint StatxTypeAndMode = 0x0003;
    private const uint StatxSize = 0x0200;
    private const int StatxBufferBytes = 256;

    // Offsets in struct statx, which has the same layout on every Linux architecture.
    private const int ModeOffset = 28;
    private const int SizeOffset = 40;

    private const int FileTypeMask = 0xF000;
    private const int RegularFileType = 0x8000;
    private const int DirectoryType = 0x4000;
    private const int CharacterDeviceType = 0x2000;
    private const int BlockDeviceType = 0x6000;
    private const int PipeType = 0x1000;
    private const int SocketType = 0xC000;

    /// <summary>
    /// Describes what a path names.
    /// </summary>
    /// <param name="fullPath">The full path to check.</param>
    /// <param name="failure">Describes the file and the code to report when the check fails.</param>
    /// <returns>The kind and size of the entry, or the failure when the operating system cannot describe it.</returns>
    public static Result<FileShape> Describe(string fullPath, BoundaryFailure failure)
    {
        if (OperatingSystem.IsLinux())
        {
            return DescribeWithStatx(fullPath, failure);
        }

        return DescribeWithAttributes(fullPath, failure);
    }

    // The path is passed as NUL-terminated UTF-8 bytes, so that no string marshalling rule applies.
    [DllImport("libc", EntryPoint = "statx", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static extern int NativeStatx(
        int directoryFileDescriptor,
        byte[] path,
        int flags,
        uint mask,
        byte[] buffer);

    private static Result<FileShape> DescribeWithStatx(string fullPath, BoundaryFailure failure)
    {
        byte[] buffer = new byte[StatxBufferBytes];
        byte[] nulTerminatedPath = Encoding.UTF8.GetBytes(fullPath + "\0");
        int status = NativeStatx(
            directoryFileDescriptor: AtFdCwd,
            path: nulTerminatedPath,
            flags: 0,
            mask: StatxTypeAndMode | StatxSize,
            buffer: buffer);
        if (status != 0)
        {
            int errorNumber = Marshal.GetLastPInvokeError();
            return failure.Fail<FileShape>(failure.DetailOr($"could not be accessed: {new Win32Exception(errorNumber).Message}"));
        }

        ushort mode = BitConverter.ToUInt16(buffer, ModeOffset);
        long length = (long)BitConverter.ToUInt64(buffer, SizeOffset);
        return Result.Success(new FileShape(KindOf(mode & FileTypeMask), length));
    }

    private static Result<FileShape> DescribeWithAttributes(string fullPath, BoundaryFailure failure)
    {
        return BoundaryGuard.Run<FileShape>(failure, () =>
        {
            FileAttributes attributes = File.GetAttributes(fullPath);
            if (attributes.HasFlag(FileAttributes.Directory))
            {
                return new FileShape(FileKind.Directory, Length: 0);
            }

            return new FileShape(FileKind.Regular, new FileInfo(fullPath).Length);
        });
    }

    private static FileKind KindOf(int typeBits)
    {
        return typeBits switch
        {
            RegularFileType => FileKind.Regular,
            DirectoryType => FileKind.Directory,
            CharacterDeviceType or BlockDeviceType => FileKind.Device,
            PipeType => FileKind.Pipe,
            SocketType => FileKind.Socket,
            _ => FileKind.Other,
        };
    }
}
