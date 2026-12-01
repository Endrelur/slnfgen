namespace SlnfGen.Contracts.Init;

/// <summary>
/// What init created, so that the command can tell the user which files to look at next.
/// </summary>
/// <param name="ConfigPath">The full path of the configuration file that was created.</param>
/// <param name="SolutionPath">The full path of the solution the configuration points at.</param>
public sealed record InitResult(string ConfigPath, string SolutionPath);
