using SlnfGen.Domain.Projects;

using System.Text;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Expands value texts against one project's properties. An undefined property expands to empty text and is recorded; a
/// construct that is not supported makes the value unknown, with the reason.
/// </summary>
/// <param name="environment">The properties of the project as they are at the point of evaluation.</param>
/// <param name="project">The project being evaluated, which gives the MSBuildProject reserved properties.</param>
/// <param name="probes">The answers about the disk, which the functions use.</param>
/// <param name="diagnostics">Where the undefined properties are recorded.</param>
internal sealed class TemplateExpander(
    PropertyEnvironment environment,
    SourceFile project,
    ProbeCache probes,
    EvaluationDiagnostics diagnostics)
{
    private static readonly ValueOutcome UndefinedMark = ValueOutcome.Unknown("\u0000undefined");

    private List<string>? recording;
    private int markedReads;

    /// <summary>
    /// Gets the answers about the disk.
    /// </summary>
    public ProbeCache Probes => probes;

    /// <summary>
    /// Gets the properties of the project, as they are at the point of evaluation.
    /// </summary>
    public PropertyEnvironment Properties => environment;

    /// <summary>
    /// Gets what the evaluation of the project could not decide.
    /// </summary>
    public EvaluationDiagnostics Diagnostics => diagnostics;

    /// <summary>
    /// Expands a template at a location.
    /// </summary>
    /// <param name="template">The parsed text.</param>
    /// <param name="file">The file that holds the text, which gives MSBuildThisFileDirectory.</param>
    /// <param name="line">The line of the element, for the findings.</param>
    /// <returns>The expanded text, or the unknown value with its reason.</returns>
    public ValueOutcome Expand(Template template, SourceFile file, int line)
    {
        if (template.LiteralText is { } literal)
        {
            // The limit applies to a literal text too, so an over-long Include never reaches the wildcard matcher.
            return literal.Length > ReferenceText.MaxFollowedLength ? ValueOutcome.TooLong() : ValueOutcome.Known(literal);
        }

        if (template.Segments.Count == 1)
        {
            ValueOutcome only = PieceOf(template.Segments[0], file, line);
            return only.IsKnown && only.Text!.Length > ReferenceText.MaxFollowedLength ? ValueOutcome.TooLong() : only;
        }

        StringBuilder builder = new();
        foreach (TemplateSegment segment in template.Segments)
        {
            ValueOutcome piece = PieceOf(segment, file, line);
            if (!piece.IsKnown)
            {
                return piece;
            }

            if (builder.Length + piece.Text!.Length > ReferenceText.MaxFollowedLength)
            {
                return ValueOutcome.TooLong();
            }

            builder.Append(piece.Text);
        }

        return ValueOutcome.Known(builder.ToString());
    }

    /// <summary>
    /// Gets the value of a property, as a reference to it would expand.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <param name="file">The file where the reference is.</param>
    /// <param name="line">The line of the element.</param>
    /// <returns>The value. An undefined property is empty and is recorded.</returns>
    public ValueOutcome ValueOf(string name, SourceFile file, int line)
    {
        if (ReservedProperties.TryValueOf(name, file, project, out string reserved))
        {
            return ValueOutcome.Known(reserved);
        }

        if (TryOperatingSystemVariable(name, out ValueOutcome system))
        {
            return system;
        }

        if (environment.TryGet(name, out ValueOutcome value))
        {
            if (environment.KeepsMarks && environment.TryGetMarked(name, out _))
            {
                markedReads++;
            }

            return value;
        }

        markedReads++;
        recording?.Add(name);
        diagnostics.Undefined(name, file, line);
        return ValueOutcome.Known(string.Empty);
    }

    /// <summary>
    /// Tells whether a template reads a property that is undefined, or whose value read one.
    /// </summary>
    /// <param name="template">The parsed text.</param>
    /// <param name="file">The file that holds the text.</param>
    /// <returns>True when the expanded text depends on an undefined property.</returns>
    public bool ReadsUndefined(Template template, SourceFile file)
    {
        foreach (string name in template.ReadNames)
        {
            if (!ReservedProperties.TryValueOf(name, file, project, out _)
                && !TryOperatingSystemVariable(name, out _)
                && (!environment.TryGet(name, out _) || environment.TryGetMarked(name, out _)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Expands a template with each undefined part marked: an undefined property becomes the mark, a property whose value
    /// read an undefined property gives its marked text, and a function that read one is marked as a whole.
    /// </summary>
    /// <param name="template">The parsed text, which <see cref="ReadsUndefined"/> said depends on an undefined property.</param>
    /// <param name="file">The file that holds the text.</param>
    /// <param name="line">The line of the element.</param>
    /// <returns>The marked text, or null when the value is unknown.</returns>
    public string? MarkedText(Template template, SourceFile file, int line)
    {
        StringBuilder builder = new();
        foreach (TemplateSegment segment in template.Segments)
        {
            if (segment is LiteralSegment literal)
            {
                builder.Append(literal.Text);
                continue;
            }

            if (segment is PropertySegment property && environment.TryGetMarked(property.Name, out string? marked))
            {
                builder.Append(marked);
                continue;
            }

            int before = markedReads;
            ValueOutcome piece = PieceOf(segment, file, line);
            if (!piece.IsKnown)
            {
                return null;
            }

            if (markedReads == before)
            {
                builder.Append(piece.Text);
            }
            else
            {
                builder.Append(PropertyEnvironment.UndefinedMark);
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// Gets the current value of a property without reporting it, as the input of a remembered evaluation.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <param name="file">The file that holds the expression.</param>
    /// <returns>The value, or a mark of its own when the property is not defined. For the operating-system read, the value is
    /// the system itself, because the functions tell linux and osx apart although $(OS) is Unix for both.</returns>
    public ValueOutcome Peek(string name, SourceFile file)
    {
        if (ReservedProperties.TryValueOf(name, file, project, out string reserved))
        {
            return ValueOutcome.Known(reserved);
        }

        if (TryOperatingSystemVariable(name, out _))
        {
            environment.TryGet(DimensionValues.OperatingSystemProperty, out ValueOutcome system);
            return system;
        }

        return environment.TryGet(name, out ValueOutcome value) ? value : UndefinedMark;
    }

    /// <summary>
    /// Starts recording the undefined properties that the next evaluation reads.
    /// </summary>
    public void StartRecording()
    {
        recording = [];
    }

    /// <summary>
    /// Stops recording and returns the undefined properties that were read, in order.
    /// </summary>
    /// <returns>The names, as often as they were read.</returns>
    public IReadOnlyList<string> StopRecording()
    {
        List<string> names = recording ?? [];
        recording = null;
        return names;
    }

    /// <summary>
    /// Gives $(OS) for the operating system of the evaluation: Windows_NT on Windows, Unix elsewhere. It is undefined while the
    /// evaluation has no operating system, which only a statement outside the dimension can see, and it is not derived when the
    /// configuration sets $(OS): the configured value is the global, as in MSBuild. The function name is always derived, so that
    /// an undefined-name check counts it as defined when the evaluation has an operating system.
    /// </summary>
    private bool TryOperatingSystemVariable(string name, out ValueOutcome value)
    {
        if (!OperatingSystems.IsReadName(name)
            || (string.Equals(name, OperatingSystems.ReadName, StringComparison.OrdinalIgnoreCase) && environment.IsConfigured(name))
            || !environment.TryGet(DimensionValues.OperatingSystemProperty, out ValueOutcome system)
            || !system.IsKnown)
        {
            value = UndefinedMark;
            return false;
        }

        value = ValueOutcome.Known(OperatingSystems.VariableOf(system.Text!));
        return true;
    }

    private ValueOutcome PieceOf(TemplateSegment segment, SourceFile file, int line)
    {
        return segment switch
        {
            LiteralSegment literal => ValueOutcome.Known(literal.Text),
            PropertySegment property => ValueOf(property.Name, file, line),
            CallSegment call => FunctionExpander.Invoke(this, call.Call, file, line),
            UnsupportedSegment unsupported => ValueOutcome.Unknown(unsupported.Reason),
            _ => ValueOutcome.Unknown("the construct is not supported"),
        };
    }
}
