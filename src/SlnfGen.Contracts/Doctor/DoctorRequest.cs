namespace SlnfGen.Contracts.Doctor;

/// <summary>
/// The options of one doctor run, as the command line sets them.
/// </summary>
/// <param name="ConfigPath">The configuration file to check.</param>
public sealed record DoctorRequest(string ConfigPath);
