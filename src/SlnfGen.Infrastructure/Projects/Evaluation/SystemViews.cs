using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The operating systems after the first, in an evaluation that the systems share. Each has the property values that differ
/// from the first system's, and its own findings. A statement whose inputs are the same under every system is evaluated once and
/// its findings go to every system; a statement whose inputs differ is evaluated for each system. When such a statement decides
/// anything but a property value differently, such as an import, a group or an item, the systems stop sharing, and each is then
/// evaluated on its own.
/// </summary>
/// <param name="state">The state of the evaluation of the first system.</param>
/// <param name="systems">The other operating systems.</param>
/// <param name="properties">The global properties of the evaluation, which the other systems take with their own system.</param>
internal sealed class SystemViews(ProjectState state, IReadOnlyList<string> systems, IReadOnlyDictionary<string, string> properties)
{
    // The properties that the Directory.Build imports and the walk over the dimensions read without a condition or a value of a
    // file, so a difference in one of them cannot be compared statement by statement.
    private static readonly string[] DirectReads =
    [
        "ImportDirectoryBuildProps",
        "ImportDirectoryBuildTargets",
        "DirectoryBuildPropsPath",
        "DirectoryBuildTargetsPath",
        "_DirectoryBuildPropsFile",
        "_DirectoryBuildTargetsFile",
        "TargetFramework",
        "TargetFrameworks",
        "TargetFrameworkIdentifier",
        "TargetFrameworkVersion",
        DimensionValues.ConfigurationsProperty,
        DimensionValues.PlatformsProperty,
    ];

    private readonly TemplateExpander[] views = Make(state, systems, properties);
    // The properties whose value differs by system. They are few, so a list is checked faster than a set is hashed, and every
    // expression of a shared evaluation is checked against it.
    private readonly List<string> differing = [];

    // One statement is evaluated at a time, so its verdicts, values and outcomes under the other systems share a buffer each.
    private readonly Verdict[] verdicts = new Verdict[systems.Count];
    private readonly ValueOutcome[] values = new ValueOutcome[systems.Count];
    private readonly SystemOutcome[] outcomes = new SystemOutcome[systems.Count];
    private bool diverged;
    private bool paused;

    /// <summary>
    /// Gets a value indicating whether the systems still share the evaluation and no statement is being settled.
    /// </summary>
    public bool IsActive => !diverged && !paused;

    /// <summary>
    /// Gets a value indicating whether the systems no longer share the evaluation.
    /// </summary>
    public bool Diverged => diverged;

    /// <summary>
    /// Gets a value indicating whether every other system took the first system's evaluation as it is: the systems still share
    /// it, and each has the first system's findings.
    /// </summary>
    public bool SharesEverything
    {
        get
        {
            if (diverged)
            {
                return false;
            }

            foreach (TemplateExpander view in views)
            {
                if (!ReferenceEquals(view.Diagnostics.Findings, state.Diagnostics.Findings))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Gets the findings of one of the other operating systems.
    /// </summary>
    /// <param name="system">The system.</param>
    /// <returns>The findings, in the order the system's evaluation would make them.</returns>
    public IReadOnlyList<UnresolvedReference> FindingsOf(string system)
    {
        for (int index = 0; index < systems.Count; index++)
        {
            if (string.Equals(systems[index], system, StringComparison.Ordinal))
            {
                return views[index].Diagnostics.Findings;
            }
        }

        return [];
    }

    /// <summary>
    /// Tells whether an expression's inputs can differ by system: it reads the operating system or a property whose value differs.
    /// </summary>
    /// <param name="names">The names that the expression can read.</param>
    /// <returns>True when the expression must be evaluated for each system.</returns>
    public bool Reads(IReadOnlyList<string> names)
    {
        for (int index = 0; index < names.Count; index++)
        {
            string name = names[index];
            if (name.Equals(OperatingSystems.ReadName, StringComparison.OrdinalIgnoreCase) || (differing.Count > 0 && IndexOfDiffering(name) >= 0))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Tells whether a property statement's inputs can differ by system: its condition or its value.
    /// </summary>
    /// <param name="property">The statement, parsed.</param>
    /// <returns>True when the statement must be evaluated for each system.</returns>
    public bool Reads(ParsedProperty property)
    {
        return (property.Condition is { } condition && Reads(condition.Reads)) || Reads(property.Value.ReadNames);
    }

    /// <summary>
    /// Evaluates a condition for every system; the systems stop sharing when the verdicts differ.
    /// </summary>
    /// <param name="condition">The parsed condition.</param>
    /// <param name="file">The file that holds the element.</param>
    /// <param name="existsDirectory">The folder that a relative Exists path starts from.</param>
    /// <param name="line">The line of the element.</param>
    /// <returns>The verdict of the first system.</returns>
    public Verdict Condition(ConditionNode condition, SourceFile file, string existsDirectory, int line)
    {
        // The other systems go first, so that their diagnostics start from the first system's as they were before the statement.
        BeginStatement();
        for (int index = 0; index < views.Length; index++)
        {
            verdicts[index] = state.ConditionIn(views[index], condition, file, existsDirectory, line, forView: true);
        }

        Pause();
        Verdict shared = state.ConditionIn(state.Expander, condition, file, existsDirectory, line, forView: false);
        Resume();
        EndStatement();
        foreach (Verdict verdict in verdicts)
        {
            if (verdict != shared)
            {
                Diverge();
                break;
            }
        }

        return shared;
    }

    /// <summary>
    /// Expands a value for every system; the systems stop sharing when the values differ.
    /// </summary>
    /// <param name="template">The parsed value.</param>
    /// <param name="file">The file that holds the text.</param>
    /// <param name="line">The line of the element.</param>
    /// <returns>The value of the first system.</returns>
    public ValueOutcome Expand(Template template, SourceFile file, int line)
    {
        BeginStatement();
        for (int index = 0; index < views.Length; index++)
        {
            values[index] = state.ExpandIn(views[index], template, file, line, forView: true);
        }

        Pause();
        ValueOutcome shared = state.ExpandIn(state.Expander, template, file, line, forView: false);
        Resume();
        EndStatement();
        foreach (ValueOutcome value in values)
        {
            if (value != shared)
            {
                Diverge();
                break;
            }
        }

        return shared;
    }

    /// <summary>
    /// Evaluates a property statement for each of the other systems, before the first system assigns it.
    /// </summary>
    /// <param name="statement">The statement, parsed.</param>
    /// <param name="file">The file that holds the statement.</param>
    /// <param name="ambient">The verdict of the conditions around the statement, which is the same under every system.</param>
    /// <returns>The value of the property under each system after the statement, in a buffer that the next statement reuses.</returns>
    public SystemOutcome[] Outcomes(ParsedProperty statement, SourceFile file, Verdict ambient)
    {
        PropertyStatement property = statement.Statement;
        ParsedCondition? parsed = statement.Condition;
        Template template = statement.Value;
        BeginStatement();
        for (int index = 0; index < views.Length; index++)
        {
            TemplateExpander view = views[index];
            Verdict own = parsed is null
                ? Verdict.True
                : state.ConditionIn(view, parsed.Node, file, file.Directory, property.Line, forView: true);
            var condition = Verdict.And(ambient, own);
            if (condition.IsFalse)
            {
                outcomes[index] = SystemOutcome.Of(view.Properties, property.Name);
                continue;
            }

            ValueOutcome value;
            if (condition.IsUnknown)
            {
                view.Diagnostics.Note(
                    UnresolvedReferenceKind.UnknownCondition,
                    file.FullPath,
                    property.Line,
                    PropertyAssignment.UnknownPropertyCondition,
                    property.Name,
                    condition.Reason);
                value = ValueOutcome.Unknown(condition.Reason);
            }
            else
            {
                value = state.ExpandIn(view, template, file, property.Line, forView: true);
            }

            string? marked = value.IsKnown ? ProjectState.MarkedTextIn(view, template, file, property.Line) : null;
            outcomes[index] = new SystemOutcome(Defined: true, value, marked);
        }

        return outcomes;
    }

    /// <summary>
    /// Records the value of a property under each of the other systems after the first system has evaluated the statement:
    /// a value that equals the first system's is read from it, and one that differs is kept for the system.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <param name="outcomes">The values under the other systems, from <see cref="Outcomes"/>.</param>
    public void Settle(string name, SystemOutcome[] outcomes)
    {
        EndStatement();
        if (state.Properties.IsConfigured(name))
        {
            return;
        }

        var shared = SystemOutcome.Of(state.Properties, name);
        bool differs = false;
        for (int index = 0; index < views.Length; index++)
        {
            SystemOutcome outcome = outcomes[index];
            if (outcome == shared)
            {
                views[index].Properties.Restore(name);
                continue;
            }

            differs = true;
            views[index].Properties.Override(name, outcome.Defined ? outcome.Value : null, outcome.Marked);
        }

        if (differs)
        {
            if (IndexOfDiffering(name) < 0)
            {
                differing.Add(name);
            }
        }
        else
        {
            RemoveDiffering(name);
        }
    }

    /// <summary>
    /// Makes every system read a property that the first system has just assigned from a statement whose inputs are the same
    /// under each, so its value is the same.
    /// </summary>
    /// <param name="name">The property name.</param>
    public void Assigned(string name)
    {
        if (differing.Count > 0 && RemoveDiffering(name))
        {
            foreach (TemplateExpander view in views)
            {
                view.Properties.Restore(name);
            }
        }
    }

    /// <summary>
    /// Stops the sharing when a property that the evaluator reads directly differs by system, since no statement compares it.
    /// </summary>
    public void CheckDirectReads()
    {
        foreach (string name in DirectReads)
        {
            if (IndexOfDiffering(name) >= 0)
            {
                Diverge();
                return;
            }
        }
    }

    /// <summary>
    /// Keeps what the first system records for itself while a statement is evaluated for it alone.
    /// </summary>
    public void Pause()
    {
        paused = true;
        state.Diagnostics.Muted = true;
    }

    /// <summary>
    /// Shares what the first system records again, unless the systems no longer share the evaluation.
    /// </summary>
    public void Resume()
    {
        paused = false;
        state.Diagnostics.Muted = diverged;
    }

    private int IndexOfDiffering(string name)
    {
        for (int index = 0; index < differing.Count; index++)
        {
            if (string.Equals(differing[index], name, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }

    private bool RemoveDiffering(string name)
    {
        int index = IndexOfDiffering(name);
        if (index < 0)
        {
            return false;
        }

        differing.RemoveAt(index);
        return true;
    }

    private void BeginStatement()
    {
        foreach (TemplateExpander view in views)
        {
            view.Diagnostics.BeginStatement();
        }
    }

    private void EndStatement()
    {
        foreach (TemplateExpander view in views)
        {
            view.Diagnostics.EndStatement();
        }
    }

    private void Diverge()
    {
        diverged = true;
        state.Diagnostics.Muted = true;
        state.Properties.Views = null;
    }

    private static TemplateExpander[] Make(ProjectState state, IReadOnlyList<string> systems, IReadOnlyDictionary<string, string> properties)
    {
        var made = new TemplateExpander[systems.Count];
        for (int index = 0; index < systems.Count; index++)
        {
            var environment = new PropertyEnvironment(properties, state.Properties.KeepsMarks, state.Properties, systems[index]);
            var diagnostics = new EvaluationDiagnostics(state.SolutionDirectory, state.Run.Findings, state.Diagnostics);
            made[index] = new TemplateExpander(environment, state.Project, state.Run.Probes, diagnostics);
        }

        return made;
    }
}
