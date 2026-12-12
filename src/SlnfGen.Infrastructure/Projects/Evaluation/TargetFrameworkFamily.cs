namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The families of target framework that the table knows.
/// </summary>
internal enum TargetFrameworkFamily
{
    /// <summary>
    /// .NET Framework, written net472 or net48.
    /// </summary>
    NetFramework,

    /// <summary>
    /// .NET Standard, written netstandard2.0.
    /// </summary>
    NetStandard,

    /// <summary>
    /// .NET Core and .NET, written netcoreapp3.1, net5.0 or net8.0-windows.
    /// </summary>
    NetCoreApp,
}
