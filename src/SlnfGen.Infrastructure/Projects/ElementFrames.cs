using System.Xml;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Tracks the open elements of a project-like file that change what an element means: a Target, where references are not
/// evaluated, and the elements that make their content conditional. A reader enters an element after it has handled it, and
/// leaves it at the matching end tag.
/// </summary>
internal sealed class ElementFrames
{
    private const string TargetElement = "Target";
    private const string ConditionAttribute = "Condition";

    private readonly Stack<FrameKind> open = new();
    private int conditionalDepth;
    private int targetDepth;

    /// <summary>
    /// The kinds of open element that the frames track.
    /// </summary>
    private enum FrameKind
    {
        Plain,
        Conditional,
        Target,
    }

    /// <summary>
    /// Gets whether the reader is inside a Target.
    /// </summary>
    public bool InTarget => targetDepth > 0;

    /// <summary>
    /// Gets whether the reader is inside an element that makes its content conditional.
    /// </summary>
    public bool InConditional => conditionalDepth > 0;

    /// <summary>
    /// Opens the element the reader is on. An empty element has no end tag, so it is not kept open.
    /// </summary>
    /// <param name="reader">The reader, positioned on an element that has been handled.</param>
    public void Enter(XmlReader reader)
    {
        if (reader.IsEmptyElement)
        {
            return;
        }

        FrameKind kind = KindOf(reader);
        open.Push(kind);
        Adjust(kind, 1);
    }

    /// <summary>
    /// Closes the innermost open element, at its end tag.
    /// </summary>
    public void Leave()
    {
        if (open.Count > 0)
        {
            Adjust(open.Pop(), -1);
        }
    }

    private static FrameKind KindOf(XmlReader reader)
    {
        if (string.Equals(reader.LocalName, TargetElement, StringComparison.Ordinal))
        {
            return FrameKind.Target;
        }

        bool conditional = reader.GetAttribute(ConditionAttribute) is not null
            || string.Equals(reader.LocalName, "Choose", StringComparison.Ordinal)
            || string.Equals(reader.LocalName, "When", StringComparison.Ordinal)
            || string.Equals(reader.LocalName, "Otherwise", StringComparison.Ordinal);
        return conditional ? FrameKind.Conditional : FrameKind.Plain;
    }

    private void Adjust(FrameKind kind, int delta)
    {
        if (kind == FrameKind.Target)
        {
            targetDepth += delta;
        }
        else if (kind == FrameKind.Conditional)
        {
            conditionalDepth += delta;
        }
    }
}
