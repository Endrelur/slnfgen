namespace SlnfGen.Contracts.Doctor;

/// <summary>
/// The options of one doctor run, as the command line sets them.
/// </summary>
/// <param name="ConfigPath">The configuration file to check.</param>
/// <param name="CollectEvidence">True to collect the facts that the evidence of a finding names, which only a JSON report shows.</param>
public sealed record DoctorRequest(string ConfigPath, bool CollectEvidence = false);
