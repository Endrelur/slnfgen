using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A file whose elements are being evaluated, by its full path and its folder. MSBuildThisFileDirectory is the folder of the
/// file that holds the expression, so each file carries its own. The reserved values are computed once, so a read does not
/// allocate.
/// </summary>
/// <param name="FullPath">The full path of the file, with forward slashes.</param>
/// <param name="Directory">The full path of the folder that holds the file, without a trailing separator.</param>
/// <param name="FileName">The file name with its extension.</param>
internal sealed record SourceFile(string FullPath, string Directory, string FileName)
{
    /// <summary>
    /// Gets the folder with a trailing slash, which is the value of MSBuildThisFileDirectory.
    /// </summary>
    public string DirectoryWithSlash { get; } = Directory + "/";

    /// <summary>
    /// Gets the file name without its extension, which is the value of MSBuildThisFileName.
    /// </summary>
    public string FileNameWithoutExtension { get; } = Path.GetFileNameWithoutExtension(FileName);

    /// <summary>
    /// Gets the extension with its dot, which is the value of MSBuildThisFileExtension.
    /// </summary>
    public string Extension { get; } = Path.GetExtension(FileName);

    /// <summary>
    /// Creates the source of a file from its path.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>The source of the file.</returns>
    public static SourceFile Of(ProjectPath path)
    {
        return new SourceFile(path.Value, path.Directory.Value, path.FileName);
    }
}
