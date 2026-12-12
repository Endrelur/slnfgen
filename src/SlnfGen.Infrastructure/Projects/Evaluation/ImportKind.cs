namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The kinds of import. A file is read; the common SDK files are not read, but they mark where the Directory.Build files are
/// imported; other external files are not read.
/// </summary>
internal enum ImportKind
{
    /// <summary>
    /// A file that is read and evaluated.
    /// </summary>
    File,

    /// <summary>
    /// Microsoft.Common.props, or Sdk.props of an SDK. It imports the Directory.Build.props that applies to the project.
    /// </summary>
    CommonProps,

    /// <summary>
    /// Microsoft.Common.targets, or Sdk.targets of an SDK. It imports the Directory.Build.targets that applies to the project.
    /// </summary>
    CommonTargets,

    /// <summary>
    /// A file of MSBuild or of an SDK, which is not read.
    /// </summary>
    External,
}
