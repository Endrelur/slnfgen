namespace SlnfGen.Contracts.Init;

/// <summary>
/// The options of one init run, as the command line sets them.
/// </summary>
/// <param name="ConfigPath">The path of the configuration file to create. Relative paths resolve against the
/// working directory.</param>
/// <param name="SolutionPath">The solution the configuration points at, or null to use the only solution in the
/// working directory.</param>
/// <param name="WorkingDirectory">The folder that relative paths and the solution search start from.</param>
public sealed record InitRequest(string ConfigPath, string? SolutionPath, string WorkingDirectory);
