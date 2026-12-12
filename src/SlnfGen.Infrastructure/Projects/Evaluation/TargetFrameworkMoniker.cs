namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A parsed target framework moniker: its family, its version, and the platform after the dash (windows in net8.0-windows), which is
/// empty when there is none.
/// </summary>
/// <param name="Family">The family of the framework.</param>
/// <param name="Version">The framework version.</param>
/// <param name="Platform">The platform name, such as windows or ios, or the empty text.</param>
internal sealed record TargetFrameworkMoniker(TargetFrameworkFamily Family, Version Version, string Platform);
