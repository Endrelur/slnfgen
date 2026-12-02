using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The Exists function. A path is resolved against the folder that the condition names, and an empty path does not exist.
/// </summary>
/// <param name="Path">The path argument.</param>
internal sealed record ExistsCondition(Template Path) : ConditionNode
{
    /// <inheritdoc />
    public override Verdict Evaluate(ConditionScope scope)
    {
        ValueOutcome path = scope.Expander.Expand(Path, scope.File, scope.Line);
        if (!path.IsKnown)
        {
            return Verdict.Unknown(path.Reason);
        }

        if (path.Text!.Length == 0)
        {
            return Verdict.False;
        }

        string full = ProjectPath.From(scope.ExistsDirectory).Combine(path.Text).Value;
        return Verdict.Of(scope.Expander.Probes.Exists(full));
    }

    /// <inheritdoc />
    public override void AddReadNames(List<string> names)
    {
        names.AddRange(Path.ReadNames);
    }
}
