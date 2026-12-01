namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A branch of a Choose that may run, with the verdict under which its statements run.
/// </summary>
/// <param name="Body">The statements of the branch.</param>
/// <param name="Ambient">The verdict of the branch: true when it is the one that runs, unknown when the evaluator cannot tell.</param>
internal readonly record struct ChosenBranch(IReadOnlyList<Statement> Body, Verdict Ambient);
