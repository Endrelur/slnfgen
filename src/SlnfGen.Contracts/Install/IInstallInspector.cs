using SlnfGen.Domain.Releases;
using SlnfGen.Domain.Results;

namespace SlnfGen.Contracts.Install;

/// <summary>
/// Describes how the running slnfgen was installed: where its executable is, which platform it runs on, and whether its
/// folder accepts a new file.
/// </summary>
public interface IInstallInspector
{
    /// <summary>
    /// Finds the executable that is running, and checks that it is a self-contained release binary.
    /// </summary>
    /// <returns>The executable and its folder, or an <see cref="Domain.Results.ErrorCode.UpdateNotSelfContained"/> failure that says how this copy was started.</returns>
    Result<InstalledExecutable> LocateExecutable();

    /// <summary>
    /// Finds the release platform of the machine that runs the tool.
    /// </summary>
    /// <returns>The platform, or an <see cref="Domain.Results.ErrorCode.UpdateUnsupportedPlatform"/> failure.</returns>
    Result<ReleasePlatform> CurrentPlatform();

    /// <summary>
    /// Checks that a new file can be created in a folder, which an update needs before it downloads anything.
    /// </summary>
    /// <param name="directory">The folder of the executable.</param>
    /// <returns>Success, or an <see cref="Domain.Results.ErrorCode.UpdateNotWritable"/> failure that names the folder.</returns>
    Result CheckWritable(string directory);
}
