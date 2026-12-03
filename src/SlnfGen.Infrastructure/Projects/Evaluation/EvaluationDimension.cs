namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A property whose values a project is evaluated for, one evaluation per value, when the slice of the project reads it.
/// </summary>
internal enum EvaluationDimension
{
    /// <summary>
    /// The target framework: one inner evaluation per entry of TargetFrameworks, with TargetFramework as a global property.
    /// </summary>
    TargetFramework,
}
