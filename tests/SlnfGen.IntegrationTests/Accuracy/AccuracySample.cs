namespace SlnfGen.IntegrationTests.Accuracy;

/// <summary>
/// One sampled project from docs/data/accuracy-samples.json: its path, whether an import or a wildcard is expected to add to its
/// closure (affected), or not (control), and the reason in one line.
/// </summary>
/// <param name="Project">The project path, relative to the solution folder, with forward slashes.</param>
/// <param name="Kind">affected or control.</param>
/// <param name="Reason">Why the project is in the sample.</param>
internal sealed record AccuracySample(string Project, string Kind, string Reason);
