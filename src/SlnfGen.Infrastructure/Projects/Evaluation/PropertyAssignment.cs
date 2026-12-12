using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Assigns the property statements of an evaluation. When the operating systems share the evaluation and a statement's inputs
/// differ by system, each system evaluates the statement and keeps its own value when it differs from the first system's.
/// </summary>
/// <param name="state">The state of the evaluation.</param>
internal sealed class PropertyAssignment(ProjectState state)
{
    /// <summary>
    /// The reason that a property is unknown when its condition cannot be decided, with the name and the reason as places.
    /// </summary>
    public const string UnknownPropertyCondition = "the condition on property '{0}' could not be decided: {1}";

    /// <summary>
    /// Assigns a property statement, when its condition holds.
    /// </summary>
    /// <param name="property">The statement.</param>
    /// <param name="file">The file that holds the statement.</param>
    /// <param name="ambient">The verdict of the conditions around the statement.</param>
    public void Assign(PropertyStatement property, SourceFile file, Verdict ambient)
    {
        // The condition and the value are looked up once, since a long text costs as much to look up as to parse a short one.
        var parsed = new ParsedProperty(
            property,
            state.Run.Expressions.Parsed(property.ConditionText),
            state.Run.Expressions.Template(property.ValueText));
        if (state.Views is { IsActive: true } views && views.Reads(parsed))
        {
            // The inputs differ by operating system: each system evaluates the statement, and keeps its own value when it differs.
            SystemOutcome[] outcomes = views.Outcomes(parsed, file, ambient);
            views.Pause();
            AssignShared(parsed, file, ambient);
            views.Resume();
            views.Settle(property.Name, outcomes);
            return;
        }

        AssignShared(parsed, file, ambient);
    }

    private void AssignShared(ParsedProperty parsed, SourceFile file, Verdict ambient)
    {
        PropertyStatement property = parsed.Statement;
        var condition = Verdict.And(ambient, state.ConditionOf(parsed.Condition, file, file.Directory, property.Line));
        if (condition.IsFalse)
        {
            return;
        }

        ValueOutcome value;
        if (condition.IsUnknown)
        {
            state.Diagnostics.Note(
                UnresolvedReferenceKind.UnknownCondition,
                file.FullPath,
                property.Line,
                UnknownPropertyCondition,
                property.Name,
                condition.Reason);
            value = ValueOutcome.Unknown(condition.Reason);
        }
        else
        {
            value = state.Expand(parsed.Value, file, property.Line);
        }

        // The marked text is taken before the assignment, so that a value that reads its own property sees the old mark.
        string? marked = value.IsKnown ? state.MarkedTextOf(parsed.Value, file, property.Line) : null;
        state.Properties.Assign(property.Name, value);
        if (marked is not null)
        {
            state.Properties.Mark(property.Name, marked);
        }
    }
}
