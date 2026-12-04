using System.Globalization;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The bounds on the folders that wildcard walks visit, so that a pattern that matches nothing cannot make a run read a whole
/// disk. The match cap bounds what a walk keeps; these bound what it reads. One walk has its own bounds, and each evaluation of
/// a project has its own budget for all the walks it expands, so a project cannot spend another project's budget.
/// </summary>
/// <param name="maxDirectories">The most folders that one walk visits, its root included.</param>
/// <param name="maxDepth">The most levels of folders below its root that one walk enters.</param>
/// <param name="maxEvaluationDirectories">The most folders that the walks of one evaluation visit together.</param>
internal sealed class WalkBudget(int maxDirectories, int maxDepth, int maxEvaluationDirectories)
{
    /// <summary>
    /// The default bound on the folders of one walk: twice the match cap. A walk whose 50,000 matches each sit in their own folder,
    /// under folders that each lead to two or more of them, visits fewer than 100,000 folders; a walk that visits more reads mostly
    /// folders that hold no match.
    /// </summary>
    public const int DefaultMaxDirectories = 2 * WildcardExpander.DefaultMaxMatches;

    /// <summary>
    /// The default bound on the depth of one walk. A Windows build without long paths stops at 260 characters, and each folder adds
    /// at least two, so a project that MSBuild builds everywhere has no file deeper than about 128 folders below a wildcard.
    /// </summary>
    public const int DefaultMaxDepth = 128;

    /// <summary>
    /// The default bound on the folders of all walks of one evaluation: ten walks of the full bound. The walk that crosses the
    /// budget is still read, so one evaluation reads at most eleven full walks, and a run at most that many for each evaluation
    /// whose patterns no earlier evaluation walked.
    /// </summary>
    public const int DefaultMaxEvaluationDirectories = 10 * DefaultMaxDirectories;

    /// <summary>
    /// Gets the most folders that one walk visits.
    /// </summary>
    public int MaxDirectories => maxDirectories;

    /// <summary>
    /// Gets the most levels of folders below its root that one walk enters.
    /// </summary>
    public int MaxDepth => maxDepth;

    /// <summary>
    /// Gets the most folders that the walks of one evaluation visit together.
    /// </summary>
    public int MaxEvaluationDirectories => maxEvaluationDirectories;

    /// <summary>
    /// Gets the reason that a walk gives when it visits more folders than <see cref="MaxDirectories"/>.
    /// </summary>
    public string DirectoriesReason => string.Format(CultureInfo.InvariantCulture, "walks more than {0} folders", maxDirectories);

    /// <summary>
    /// Gets the reason that a walk gives when it goes deeper than <see cref="MaxDepth"/>.
    /// </summary>
    public string DepthReason => string.Format(CultureInfo.InvariantCulture, "goes deeper than {0} folders", maxDepth);

    /// <summary>
    /// Gets the reason that a wildcard gives when the evaluation that expands it has spent its budget.
    /// </summary>
    public string EvaluationReason => string.Format(
        CultureInfo.InvariantCulture,
        "is past the {0} folders that the wildcards of one evaluation of the project may walk",
        maxEvaluationDirectories);

    /// <summary>
    /// Makes the budget with the default bounds.
    /// </summary>
    /// <returns>The budget.</returns>
    public static WalkBudget Default()
    {
        return new WalkBudget(DefaultMaxDirectories, DefaultMaxDepth, DefaultMaxEvaluationDirectories);
    }
}
