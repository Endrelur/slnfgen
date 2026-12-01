namespace SlnfGen.Contracts.Install;

/// <summary>
/// The executable that is running and the folder it is in.
/// </summary>
/// <param name="Path">The full path of the executable.</param>
/// <param name="Directory">The folder that holds the executable.</param>
public sealed record InstalledExecutable(string Path, string Directory);
