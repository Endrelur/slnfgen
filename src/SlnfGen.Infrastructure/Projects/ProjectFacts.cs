namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// The facts of a project file that decide which Directory.Build files MSBuild imports for it.
/// </summary>
/// <param name="SdkStyle">True when the project or one of its imports names an SDK, which imports both Directory.Build files.</param>
/// <param name="ImportsCommonProps">True when the project imports Microsoft.Common.props itself, which imports Directory.Build.props.</param>
/// <param name="ImportsCommonTargets">True when the project imports Microsoft.Common.targets itself, which imports Directory.Build.targets.</param>
/// <param name="PlainImports">The Project text of each import that the project performs without a condition, in document order.</param>
internal sealed record ProjectFacts(
    bool SdkStyle,
    bool ImportsCommonProps,
    bool ImportsCommonTargets,
    IReadOnlyList<string> PlainImports);
