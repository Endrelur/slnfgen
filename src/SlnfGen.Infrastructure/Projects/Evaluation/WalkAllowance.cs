namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// What is left of the walk budget of one evaluation. Each wildcard that the evaluation expands is charged the folders that its
/// walk visits, whether the run walked it for this evaluation or for another one, so what an evaluation may expand depends on
/// its own wildcards only, and not on the order or the threads that read the projects.
/// </summary>
/// <param name="budget">The bounds of the run.</param>
internal sealed class WalkAllowance(WalkBudget budget)
{
    private int left = budget.MaxEvaluationDirectories;

    /// <summary>
    /// Gets a value indicating whether the evaluation has spent its budget, so that no further wildcard is walked.
    /// </summary>
    public bool IsSpent => left == 0;

    /// <summary>
    /// Gets the result of a wildcard that the evaluation can no longer walk: no file, with the reason.
    /// </summary>
    /// <returns>The stopped result.</returns>
    public WildcardMatches Spent()
    {
        return new WildcardMatches([], Capped: false, StopReason: budget.EvaluationReason);
    }

    /// <summary>
    /// Charges the folders of a walk to the evaluation.
    /// </summary>
    /// <param name="matches">The result of the walk.</param>
    /// <returns>The result, or the stopped result when the walk costs more than what is left; the budget is then spent.</returns>
    public WildcardMatches Charge(WildcardMatches matches)
    {
        if (matches.Folders > left)
        {
            left = 0;
            return Spent();
        }

        left -= matches.Folders;
        return matches;
    }
}
