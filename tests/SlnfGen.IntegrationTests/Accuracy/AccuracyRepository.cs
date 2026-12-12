namespace SlnfGen.IntegrationTests.Accuracy;

/// <summary>
/// The sampled projects of one repository and the solution that they are read from.
/// </summary>
/// <param name="Solution">The solution, relative to the fixture root.</param>
/// <param name="Samples">The sampled projects, in file order.</param>
internal sealed record AccuracyRepository(string Solution, IReadOnlyList<AccuracySample> Samples);
