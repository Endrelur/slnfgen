using System.Collections.Concurrent;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Remembers, for each condition and value at a place of an imported file, the outcome for the values that it read. A
/// statement whose inputs are the same for every project of a chain, which is most of the slice, is then evaluated once per
/// run, and the undefined properties it read are reported again for each project. A place whose inputs differ from project to
/// project, such as one that reads MSBuildProjectName, stops being remembered after a few projects.
/// </summary>
internal sealed class EvaluationMemo
{
    private readonly ConcurrentDictionary<Place, MemoSlot> slots = new();
    private int evaluations;
    private int viewEvaluations;

    /// <summary>
    /// Gets how many conditions and values of imported files were evaluated rather than taken from an earlier evaluation.
    /// </summary>
    public int Evaluations => Volatile.Read(ref evaluations);

    /// <summary>
    /// Gets how many of the evaluations were made for an operating system other than the first, in an evaluation that the
    /// systems share.
    /// </summary>
    public int ViewEvaluations => Volatile.Read(ref viewEvaluations);

    /// <summary>
    /// Evaluates a condition, or returns the outcome of an earlier evaluation with the same inputs.
    /// </summary>
    /// <param name="node">The parsed condition.</param>
    /// <param name="scope">What the condition is evaluated against.</param>
    /// <param name="inputs">A buffer for the input values of the project.</param>
    /// <param name="forView">True when the condition is evaluated for an operating system other than the first.</param>
    /// <returns>The verdict.</returns>
    public Verdict Condition(ConditionNode node, ConditionScope scope, MemoInputs inputs, bool forView = false)
    {
        MemoSlot slot = slots.GetOrAdd(new Place(node, scope.File, scope.Line), static place => MemoSlot.For(place.Node));
        if (slot.IsVolatile)
        {
            Count(forView);
            return node.Evaluate(scope);
        }

        Span<ValueOutcome> current = inputs.Read(slot.Names, scope.Expander, scope.File);
        string? existsDirectory = slot.UsesExists ? scope.ExistsDirectory : null;
        if (slot.TryFind(current, existsDirectory, out MemoEntry? known))
        {
            Replay(known, scope.Expander, scope.File, scope.Line);
            return known.Verdict;
        }

        Count(forView);
        scope.Expander.StartRecording();
        Verdict verdict = node.Evaluate(scope);
        slot.Add(new MemoEntry(current.ToArray(), existsDirectory, verdict, default, scope.Expander.StopRecording()));
        return verdict;
    }

    /// <summary>
    /// Expands a value, or returns the outcome of an earlier expansion with the same inputs.
    /// </summary>
    /// <param name="template">The parsed value.</param>
    /// <param name="expander">The expander of the project.</param>
    /// <param name="file">The file that holds the value.</param>
    /// <param name="line">The line of the value.</param>
    /// <param name="inputs">A buffer for the input values of the project.</param>
    /// <param name="forView">True when the value is expanded for an operating system other than the first.</param>
    /// <returns>The value.</returns>
    public ValueOutcome Value(
        Template template,
        TemplateExpander expander,
        SourceFile file,
        int line,
        MemoInputs inputs,
        bool forView = false)
    {
        MemoSlot slot = slots.GetOrAdd(new Place(template, file, line), static place => MemoSlot.For(place.Node));
        if (slot.IsVolatile)
        {
            Count(forView);
            return expander.Expand(template, file, line);
        }

        Span<ValueOutcome> current = inputs.Read(slot.Names, expander, file);
        if (slot.TryFind(current, existsDirectory: null, out MemoEntry? known))
        {
            Replay(known, expander, file, line);
            return known.Value;
        }

        Count(forView);
        expander.StartRecording();
        ValueOutcome value = expander.Expand(template, file, line);
        slot.Add(new MemoEntry(current.ToArray(), ExistsDirectory: null, Verdict.True, value, expander.StopRecording()));
        return value;
    }

    private void Count(bool forView)
    {
        Interlocked.Increment(ref evaluations);
        if (forView)
        {
            Interlocked.Increment(ref viewEvaluations);
        }
    }

    private static void Replay(MemoEntry entry, TemplateExpander expander, SourceFile file, int line)
    {
        foreach (string name in entry.Undefined)
        {
            expander.Diagnostics.Undefined(name, file, line);
        }
    }

    /// <summary>
    /// A condition or template at one line of one file, compared by the parsed node's identity.
    /// </summary>
    private readonly struct Place(object node, SourceFile file, int line) : IEquatable<Place>
    {
        public object Node => node;

        public bool Equals(Place other)
        {
            return ReferenceEquals(node, other.Node) && ReferenceEquals(file, other.File) && line == other.Line;
        }

        public override bool Equals(object? obj)
        {
            return obj is Place other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(
                System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(node),
                System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(file),
                line);
        }

        private SourceFile File => file;

        private int Line => line;
    }
}
