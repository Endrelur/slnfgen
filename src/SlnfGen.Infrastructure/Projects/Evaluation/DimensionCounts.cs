namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Counts the evaluations of a run that set a value of a dimension, such as one inner evaluation per target framework, so
/// that a test can pin the cost of the dimensions. A project that reads no dimension adds none.
/// </summary>
internal sealed class DimensionCounts
{
    private readonly int[] counts = new int[Enum.GetValues<EvaluationDimension>().Length];

    /// <summary>
    /// Gets the number of evaluations for the values of a dimension.
    /// </summary>
    /// <param name="dimension">The dimension.</param>
    /// <returns>The number of evaluations.</returns>
    public int Of(EvaluationDimension dimension)
    {
        return Volatile.Read(ref counts[(int)dimension]);
    }

    /// <summary>
    /// Counts one evaluation for a value of a dimension.
    /// </summary>
    /// <param name="dimension">The dimension.</param>
    public void Count(EvaluationDimension dimension)
    {
        Interlocked.Increment(ref counts[(int)dimension]);
    }

    /// <summary>
    /// Counts several evaluations of a dimension.
    /// </summary>
    /// <param name="dimension">The dimension.</param>
    /// <param name="evaluations">The number of evaluations.</param>
    public void Count(EvaluationDimension dimension, int evaluations)
    {
        Interlocked.Add(ref counts[(int)dimension], evaluations);
    }
}
