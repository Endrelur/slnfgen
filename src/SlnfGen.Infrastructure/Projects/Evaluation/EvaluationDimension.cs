namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A property whose values a project is evaluated for, one evaluation per value, when the slice of the project reads it.
/// </summary>
internal enum EvaluationDimension
{
    /// <summary>
    /// The configuration: one evaluation per entry of Configurations, with Configuration as a global property.
    /// </summary>
    Configuration,

    /// <summary>
    /// The platform: one evaluation per entry of Platforms, with Platform as a global property.
    /// </summary>
    Platform,

    /// <summary>
    /// The target framework: one inner evaluation per entry of TargetFrameworks, with TargetFramework as a global property.
    /// </summary>
    TargetFramework,

    /// <summary>
    /// The operating system: one outer evaluation per operating system, with the internal global property of the system, and $(OS) derived from it.
    /// </summary>
    OperatingSystem,
}
