using SlnfGen.Infrastructure.Projects.Sdks;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Decides which file of the package folder an SDK import reads, for the msbuildSdks option, and reports a pinned SDK that is not
/// read (GEN009) in the project's findings.
/// </summary>
internal static class SdkImportFile
{
    /// <summary>
    /// Gets the Sdk.props or Sdk.targets that an import of a pinned SDK reads.
    /// </summary>
    /// <param name="import">The import, of kind CommonProps or CommonTargets.</param>
    /// <param name="state">The state of the evaluation, which takes the finding.</param>
    /// <returns>The full path of the file, or null when the import reads no file of the package folder.</returns>
    public static string? Of(ImportStatement import, ProjectState state)
    {
        if (import.Sdk is not { } sdk)
        {
            return null;
        }

        SdkResolution resolution = state.Run.Sdks.Resolve(sdk, state.SdkPackageFolder());
        if (resolution.Finding is { } finding)
        {
            // An SDK's Sdk.props and Sdk.targets are two imports of one SDK; the project reports it once.
            if (!state.Diagnostics.Findings.Contains(finding))
            {
                state.Diagnostics.Record(finding);
            }

            return null;
        }

        return import.Kind == ImportKind.CommonProps ? resolution.PropsPath : resolution.TargetsPath;
    }
}
