using System.Globalization;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The bounds on the folders that the wildcard walks of one run visit, so that a pattern that matches nothing cannot make a run
/// read a whole disk (security review F3). The match cap bounds what a walk keeps; these bound what it reads. Projects read in
/// parallel share the run's budget.
/// </summary>
/// <param name="maxDirectories">The most folders that one walk visits, its root included.</param>
/// <param name="maxDepth">The most levels of folders below its root that one walk enters.</param>
/// <param name="maxRunDirectories">The most folders that all walks of the run visit together.</param>
internal sealed class WalkBudget(int maxDirectories, int maxDepth, int maxRunDirectories)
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
    /// The default bound on the folders of all walks of one run: ten walks of the full bound. A repository whose wildcards share
    /// their roots walks far fewer, since each pattern is walked once per run.
    /// </summary>
    public const int DefaultMaxRunDirectories = 10 * DefaultMaxDirectories;

    private readonly string runReason = string.Format(CultureInfo.InvariantCulture, "is past the {0} folders that the wildcards of one run may walk", maxRunDirectories);
    private int runDirectoriesLeft = maxRunDirectories;

    /// <summary>
    /// Gets the most folders that one walk visits.
    /// </summary>
    public int MaxDirectories => maxDirectories;

    /// <summary>
    /// Gets the most levels of folders below its root that one walk enters.
    /// </summary>
    public int MaxDepth => maxDepth;

    /// <summary>
    /// Gets the reason that a walk gives when it visits more folders than <see cref="MaxDirectories"/>.
    /// </summary>
    public string DirectoriesReason => string.Format(CultureInfo.InvariantCulture, "walks more than {0} folders", maxDirectories);

    /// <summary>
    /// Gets the reason that a walk gives when it goes deeper than <see cref="MaxDepth"/>.
    /// </summary>
    public string DepthReason => string.Format(CultureInfo.InvariantCulture, "goes deeper than {0} folders", maxDepth);

    /// <summary>
    /// Gets the reason that a walk gives when the run has spent its budget.
    /// </summary>
    public string RunReason => runReason;

    /// <summary>
    /// Makes the budget of a run with the default bounds.
    /// </summary>
    /// <returns>The budget.</returns>
    public static WalkBudget Default()
    {
        return new WalkBudget(DefaultMaxDirectories, DefaultMaxDepth, DefaultMaxRunDirectories);
    }

    /// <summary>
    /// Takes one folder from the budget of the run.
    /// </summary>
    /// <returns>False when the run has no folder left.</returns>
    public bool TryTakeFolder()
    {
        return Interlocked.Decrement(ref runDirectoriesLeft) >= 0;
    }
}
