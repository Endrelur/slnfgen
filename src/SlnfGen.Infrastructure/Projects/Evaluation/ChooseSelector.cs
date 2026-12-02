using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Chooses the branches of a Choose element as MSBuild does: the first When whose condition holds runs, and otherwise the
/// Otherwise branch runs. When a condition cannot be decided, every branch from that point on may run, so each is kept with an
/// unknown verdict, and the Choose is reported.
/// </summary>
internal static class ChooseSelector
{
    /// <summary>
    /// Lists the branches that may run.
    /// </summary>
    /// <param name="choose">The Choose element.</param>
    /// <param name="state">The project being evaluated.</param>
    /// <param name="file">The file that holds the Choose.</param>
    /// <param name="existsDirectory">The folder that a relative Exists path starts from.</param>
    /// <param name="ambient">The verdict of the conditions that enclose the Choose.</param>
    /// <returns>The branches that may run, in document order.</returns>
    public static List<ChosenBranch> Select(
        ChooseStatement choose,
        ProjectState state,
        SourceFile file,
        string existsDirectory,
        Verdict ambient)
    {
        List<ChosenBranch> chosen = [];
        Verdict undecided = Verdict.True;
        bool taken = false;
        foreach (Branch branch in choose.Whens)
        {
            Verdict condition = state.ConditionOf(branch.ConditionText, file, existsDirectory, choose.Line);
            if (condition.IsFalse)
            {
                continue;
            }

            if (condition.IsTrue)
            {
                chosen.Add(new ChosenBranch(branch.Body, Verdict.And(ambient, undecided)));
                taken = true;
                break;
            }

            undecided = undecided.IsUnknown ? undecided : condition;
            chosen.Add(new ChosenBranch(branch.Body, Verdict.And(ambient, condition)));
        }

        if (!taken && choose.Otherwise is not null)
        {
            chosen.Add(new ChosenBranch(choose.Otherwise, Verdict.And(ambient, undecided)));
        }

        if (undecided.IsUnknown)
        {
            state.Diagnostics.Note(
                UnresolvedReferenceKind.UnknownCondition,
                file.FullPath,
                choose.Line,
                "a Choose could not be decided: {0}; every branch that may run is kept",
                undecided.Reason);
        }

        return chosen;
    }
}
