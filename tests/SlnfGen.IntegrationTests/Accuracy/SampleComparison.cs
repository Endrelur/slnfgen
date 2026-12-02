namespace SlnfGen.IntegrationTests.Accuracy;

/// <summary>
/// The closure that slnfgen wrote for one sampled project, compared with the MSBuild closure of the same project.
/// </summary>
/// <param name="Project">The sampled project.</param>
/// <param name="Kind">affected or control, from the sample list.</param>
/// <param name="TruthCount">The number of projects in the MSBuild closure.</param>
/// <param name="Matched">The projects in both closures.</param>
/// <param name="Missed">The projects in the MSBuild closure that slnfgen did not write.</param>
/// <param name="Extra">The projects that slnfgen wrote and MSBuild does not have in the closure.</param>
internal sealed record SampleComparison(
    string Project,
    string Kind,
    int TruthCount,
    IReadOnlyList<string> Matched,
    IReadOnlyList<string> Missed,
    IReadOnlyList<string> Extra);
