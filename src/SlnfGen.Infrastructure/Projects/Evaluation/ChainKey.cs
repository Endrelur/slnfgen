namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Names a chain: the Directory.Build files that a project imports when nothing changes their paths, and the names of the
/// global properties, which decide which names a file can change.
/// </summary>
/// <param name="PropsPath">The full path of the nearest Directory.Build.props, or null.</param>
/// <param name="TargetsPath">The full path of the nearest Directory.Build.targets, or null.</param>
/// <param name="Globals">The names of the global properties, compared without their values.</param>
internal sealed record ChainKey(string? PropsPath, string? TargetsPath, GlobalNames Globals);
