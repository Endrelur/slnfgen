using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A file whose elements are being evaluated, by its full path and its folder. MSBuildThisFileDirectory is the folder of the
/// file that holds the expression, so each file carries its own.
/// </summary>
/// <param name="FullPath">The full path of the file, with forward slashes.</param>
/// <param name="Directory">The full path of the folder that holds the file, without a trailing separator.</param>
/// <param name="FileName">The file name with its extension.</param>
internal sealed record SourceFile(string FullPath, string Directory, string FileName)
{
    /// <summary>
    /// Describes a file by its normalised path.
    /// </summary>
    /// <param name="path">The normalised full path.</param>
    /// <returns>The source file.</returns>
    public static SourceFile Of(ProjectPath path)
    {
        return new SourceFile(path.Value, path.Directory.Value, path.FileName);
    }
}
