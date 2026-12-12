namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A buffer, one per project, that holds the current values of the names an expression can read, so that looking up a
/// remembered evaluation allocates nothing.
/// </summary>
internal sealed class MemoInputs
{
    private ValueOutcome[] buffer = [];

    /// <summary>
    /// Reads the current values of names.
    /// </summary>
    /// <param name="names">The names.</param>
    /// <param name="expander">The expander of the project.</param>
    /// <param name="file">The file that holds the expression, which decides the reserved properties of the file.</param>
    /// <returns>The values, in the order of the names. An undefined name has a value of its own.</returns>
    public Span<ValueOutcome> Read(string[] names, TemplateExpander expander, SourceFile file)
    {
        if (buffer.Length < names.Length)
        {
            buffer = new ValueOutcome[Math.Max(names.Length, 8)];
        }

        Span<ValueOutcome> values = buffer.AsSpan(0, names.Length);
        for (int index = 0; index < names.Length; index++)
        {
            values[index] = expander.Peek(names[index], file);
        }

        return values;
    }
}
