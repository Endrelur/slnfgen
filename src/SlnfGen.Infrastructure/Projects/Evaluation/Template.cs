namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The parsed form of a value text, such as an attribute or a property value. It is parsed once per file, and each project
/// expands it against its own properties.
/// </summary>
internal sealed class Template(string raw, IReadOnlyList<TemplateSegment> segments)
{
    /// <summary>
    /// Gets the text of a template that has no reference, so that it can be used without expansion, or null when it has one.
    /// </summary>
    public string? LiteralText { get; } = LiteralOf(segments);

    /// <summary>
    /// Gets the text as written.
    /// </summary>
    public string Raw { get; } = raw;

    /// <summary>
    /// Gets the pieces of the text.
    /// </summary>
    public IReadOnlyList<TemplateSegment> Segments { get; } = segments;

    /// <summary>
    /// Gets the names of the properties that expanding the text reads, including the property and the arguments of a function,
    /// in the order they appear. A name can appear more than once.
    /// </summary>
    public IReadOnlyList<string> ReadNames { get; } = NamesOf(segments);

    /// <summary>
    /// Creates a template of plain text, with no reference.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The template.</returns>
    public static Template Literal(string text)
    {
        return new Template(text, text.Length == 0 ? [] : [new LiteralSegment(text)]);
    }

    private static string[] NamesOf(IReadOnlyList<TemplateSegment> segments)
    {
        List<string>? names = null;
        foreach (TemplateSegment segment in segments)
        {
            if (segment is PropertySegment property)
            {
                names ??= [];
                names.Add(property.Name);
            }
            else if (segment is CallSegment call)
            {
                names ??= [];
                AddCallNames(call.Call, names);
            }
        }

        return names is null ? [] : [.. names];
    }

    private static void AddCallNames(FunctionCall call, List<string> names)
    {
        if (call.Property is not null)
        {
            names.Add(call.Property);
        }

        if (call.ReadsOperatingSystem)
        {
            names.Add(OperatingSystems.FunctionReadName);
        }

        if (call.Receiver is not null)
        {
            names.AddRange(call.Receiver.ReadNames);
        }

        foreach (Template argument in call.Arguments)
        {
            names.AddRange(argument.ReadNames);
        }
    }

    private static string? LiteralOf(IReadOnlyList<TemplateSegment> segments)
    {
        if (segments.Count == 0)
        {
            return string.Empty;
        }

        return segments.Count == 1 && segments[0] is LiteralSegment literal ? literal.Text : null;
    }
}
