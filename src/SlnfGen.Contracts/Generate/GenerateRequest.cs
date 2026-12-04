namespace SlnfGen.Contracts.Generate;

/// <summary>
/// The options of one generate run, as the command line sets them.
/// </summary>
/// <param name="ConfigPath">The configuration file to generate from.</param>
/// <param name="DryRun">True to compute the result without writing any file.</param>
/// <param name="ShowDiff">True to include the differences from the files on disk in the report.</param>
/// <param name="CheckOnly">True to report drift without writing, for use in continuous integration.</param>
/// <param name="Parallelism">The number of workers that read project files. One means a single thread.</param>
/// <param name="CollectEvidence">True to collect the facts that the evidence of a finding names, which only a JSON report shows.
/// False keeps the run lean: the findings are the same, and their evidence names no sites, functions or edges.</param>
public sealed record GenerateRequest(
    string ConfigPath,
    bool DryRun,
    bool ShowDiff,
    bool CheckOnly,
    int Parallelism,
    bool CollectEvidence = false);
