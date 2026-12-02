namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A parsed condition. Evaluating it against the properties of the moment gives a verdict.
/// </summary>
internal abstract record ConditionNode
{
    /// <summary>
    /// Evaluates the condition.
    /// </summary>
    /// <param name="scope">The properties and files that the condition reads.</param>
    /// <returns>True, false, or unknown with the reason.</returns>
    public abstract Verdict Evaluate(ConditionScope scope);

    /// <summary>
    /// Adds the names of the properties that evaluating the condition can read.
    /// </summary>
    /// <param name="names">The list that receives the names. A name can be added more than once.</param>
    public abstract void AddReadNames(List<string> names);
}
