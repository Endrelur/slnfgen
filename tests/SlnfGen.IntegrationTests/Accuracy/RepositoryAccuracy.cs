namespace SlnfGen.IntegrationTests.Accuracy;

/// <summary>
/// The accuracy of one repository over its samples: the totals of the sample comparisons.
/// </summary>
/// <param name="Repository">The name of the repository.</param>
/// <param name="Samples">One comparison per sampled project.</param>
internal sealed record RepositoryAccuracy(string Repository, IReadOnlyList<SampleComparison> Samples)
{
    private const string AffectedKind = "affected";

    /// <summary>
    /// Gets the number of ground-truth projects over all samples.
    /// </summary>
    public int TruthCount => Samples.Sum(sample => sample.TruthCount);

    /// <summary>
    /// Gets the number of ground-truth projects that slnfgen wrote.
    /// </summary>
    public int Found => Samples.Sum(sample => sample.Matched.Count);

    /// <summary>
    /// Gets the number of ground-truth projects that slnfgen did not write.
    /// </summary>
    public int Missed => Samples.Sum(sample => sample.Missed.Count);

    /// <summary>
    /// Gets the number of projects that slnfgen wrote and MSBuild does not have.
    /// </summary>
    public int Extra => Samples.Sum(sample => sample.Extra.Count);

    /// <summary>
    /// Gets the share of ground-truth projects that slnfgen wrote, from 0 to 1.
    /// </summary>
    public double Share => ShareOf(Samples);

    /// <summary>
    /// Gets the share of ground-truth projects that slnfgen wrote over the affected samples only, the measure of the aspnetcore
    /// criterion. Controls are counted in <see cref="Share"/>.
    /// </summary>
    public double AffectedShare => ShareOf(Samples.Where(sample => string.Equals(sample.Kind, AffectedKind, StringComparison.Ordinal)).ToList());

    /// <summary>
    /// Gets the number of affected samples.
    /// </summary>
    public int AffectedCount => Samples.Count(sample => string.Equals(sample.Kind, AffectedKind, StringComparison.Ordinal));

    private static double ShareOf(IReadOnlyList<SampleComparison> samples)
    {
        int truth = samples.Sum(sample => sample.TruthCount);
        int matched = samples.Sum(sample => sample.Matched.Count);
        return truth == 0 ? 1.0 : matched / (double)truth;
    }
}
