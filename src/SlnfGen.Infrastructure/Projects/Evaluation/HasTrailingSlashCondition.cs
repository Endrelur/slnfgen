namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The HasTrailingSlash function: true when the text ends with a directory separator.
/// </summary>
/// <param name="Path">The text argument.</param>
internal sealed record HasTrailingSlashCondition(Template Path) : ConditionNode
{
    /// <inheritdoc />
    public override Verdict Evaluate(ConditionScope scope)
    {
        ValueOutcome path = scope.Expander.Expand(Path, scope.File, scope.Line);
        if (!path.IsKnown)
        {
            return Verdict.Unknown(path.Reason);
        }

        string text = path.Text!;
        return Verdict.Of(text.Length > 0 && text[^1] is '/' or '\\');
    }

    /// <inheritdoc />
    public override void AddReadNames(List<string> names)
    {
        names.AddRange(Path.ReadNames);
    }
}
