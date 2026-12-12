using System.Text;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Parses a value text into its segments. A text with no reference is returned as a literal without a scan of each character.
/// </summary>
internal static class TemplateParser
{
    private const char Dollar = '$';
    private const char At = '@';
    private const char Percent = '%';
    private const char OpenParen = '(';
    private const string OpenParenText = "(";
    private const char CloseParen = ')';
    private const char Quote = '\'';
    private const char Comma = ',';
    private const char OpenBracket = '[';
    private const string ClassSeparator = "]::";
    private const string ItemListReason = "item lists are not evaluated";
    private const string MetadataReason = "metadata is not evaluated";

    /// <summary>
    /// Parses a value text.
    /// </summary>
    /// <param name="raw">The text as written in the file.</param>
    /// <returns>The template.</returns>
    public static Template Parse(string raw)
    {
        if (raw.IndexOfAny([Dollar, At, Percent]) < 0)
        {
            return Template.Literal(raw);
        }

        List<TemplateSegment> segments = [];
        StringBuilder literal = new();
        int position = 0;
        while (position < raw.Length)
        {
            if (IsReferenceStart(raw, position))
            {
                FlushLiteral(literal, segments);
                int close = FindClose(raw, position + 1);
                if (close < 0)
                {
                    segments.Add(new UnsupportedSegment("a reference is not closed"));
                    break;
                }

                segments.Add(SegmentOf(raw, position, close));
                position = close + 1;
            }
            else
            {
                literal.Append(raw[position]);
                position++;
            }
        }

        FlushLiteral(literal, segments);
        return new Template(raw, segments);
    }

    /// <summary>
    /// Splits the argument list of a call, respecting quotes and nested parentheses, and parses each argument.
    /// </summary>
    /// <param name="arguments">The text between the parentheses of a call.</param>
    /// <returns>The arguments as templates. A quoted argument is parsed without its quotes.</returns>
    public static List<Template> ParseArguments(string arguments)
    {
        List<Template> parsed = [];
        if (arguments.Trim().Length == 0)
        {
            return parsed;
        }

        foreach (string piece in SplitTopLevel(arguments))
        {
            parsed.Add(ArgumentOf(piece.Trim()));
        }

        return parsed;
    }

    private static List<string> SplitTopLevel(string text)
    {
        List<string> pieces = [];
        int depth = 0;
        bool quoted = false;
        int start = 0;
        for (int index = 0; index < text.Length; index++)
        {
            char current = text[index];
            if (current == Quote)
            {
                quoted = !quoted;
            }
            else if (!quoted)
            {
                depth = DepthAfter(current, depth);
                if (current == Comma && depth == 0)
                {
                    pieces.Add(text[start..index]);
                    start = index + 1;
                }
            }
        }

        pieces.Add(text[start..]);
        return pieces;
    }

    private static int DepthAfter(char current, int depth)
    {
        return current switch
        {
            OpenParen => depth + 1,
            CloseParen => depth - 1,
            _ => depth,
        };
    }

    /// <summary>
    /// Removes the quotes of a quoted text and parses what is inside them.
    /// </summary>
    /// <param name="text">The text, quoted or not.</param>
    /// <returns>The template of the unquoted text.</returns>
    public static Template ArgumentOf(string text)
    {
        bool quoted = text.Length >= 2 && text[0] == Quote && text[^1] == Quote;
        return Parse(quoted ? text[1..^1] : text);
    }

    /// <summary>
    /// Finds the parenthesis that closes the one at the given position, skipping quoted text.
    /// </summary>
    /// <param name="text">The text to search.</param>
    /// <param name="openIndex">The position of the opening parenthesis.</param>
    /// <returns>The position of the closing parenthesis, or -1 when there is none.</returns>
    public static int FindClose(string text, int openIndex)
    {
        int depth = 0;
        bool quoted = false;
        for (int index = openIndex; index < text.Length; index++)
        {
            char current = text[index];
            if (current == Quote)
            {
                quoted = !quoted;
            }
            else if (!quoted && current == OpenParen)
            {
                depth++;
            }
            else if (!quoted && current == CloseParen)
            {
                depth--;
                if (depth == 0)
                {
                    return index;
                }
            }
        }

        return -1;
    }

    private static bool IsReferenceStart(string raw, int position)
    {
        return position + 1 < raw.Length && raw[position + 1] == OpenParen && raw[position] is Dollar or At or Percent;
    }

    private static TemplateSegment SegmentOf(string raw, int start, int close)
    {
        char kind = raw[start];
        if (kind == At)
        {
            return new UnsupportedSegment(ItemListReason);
        }

        if (kind == Percent)
        {
            return new UnsupportedSegment(MetadataReason);
        }

        return ReferenceOf(raw[(start + 2)..close]);
    }

    private static TemplateSegment ReferenceOf(string inner)
    {
        if (inner.StartsWith(OpenBracket))
        {
            return StaticCallOf(inner);
        }

        if (inner.Contains('.', StringComparison.Ordinal))
        {
            return PropertyCallOf(inner);
        }

        return IsName(inner) ? new PropertySegment(inner) : new UnsupportedSegment($"'{inner}' is not a supported reference");
    }

    private static TemplateSegment StaticCallOf(string inner)
    {
        int separator = inner.IndexOf(ClassSeparator, StringComparison.Ordinal);
        if (separator < 0)
        {
            return new UnsupportedSegment($"'{inner}' is not a supported function");
        }

        string className = inner[1..separator];
        string rest = inner[(separator + ClassSeparator.Length)..];
        if (!rest.Contains(OpenParenText, StringComparison.Ordinal))
        {
            // A static member without parentheses, such as OSPlatform::Windows. Only the evaluator knows which members exist.
            return IsName(rest) ? new CallSegment(new FunctionCall(className, Property: null, rest, [], IsMember: true)) : new UnsupportedSegment($"'{inner}' is not a supported function");
        }

        int open = rest.IndexOf(OpenParenText, StringComparison.Ordinal);
        if (!rest.EndsWith(CloseParen))
        {
            return new UnsupportedSegment($"'{inner}' is not a supported function");
        }

        string method = rest[..open];
        List<Template> arguments = ParseArguments(rest[(open + 1)..^1]);
        return new CallSegment(new FunctionCall(className, Property: null, method, arguments));
    }

    /// <summary>
    /// Reads a call on a property, or a chain of calls: X.TrimEnd('/').ToLowerInvariant() calls ToLowerInvariant on the value of
    /// X.TrimEnd('/'), which is read as a template of its own.
    /// </summary>
    private static TemplateSegment PropertyCallOf(string inner)
    {
        int dot = LastTopLevelDot(inner);
        if (dot < 0)
        {
            return new UnsupportedSegment($"'{inner}' is not a supported reference");
        }

        string receiverText = inner[..dot];
        string call = inner[(dot + 1)..];
        int open = call.IndexOf(OpenParenText, StringComparison.Ordinal);
        if (open < 0 || !call.EndsWith(CloseParen))
        {
            return new UnsupportedSegment($"'{inner}' is not a supported reference");
        }

        string method = call[..open];
        List<Template> arguments = ParseArguments(call[(open + 1)..^1]);
        if (receiverText.Contains(OpenParenText, StringComparison.Ordinal))
        {
            Template receiver = Parse("$(" + receiverText + ")");
            return new CallSegment(new FunctionCall(ClassName: null, Property: null, method, arguments, receiver));
        }

        // MSBuild rejects a property name with a colon; the tool keeps its own values under such names, which no project reads.
        if (receiverText.Contains(':', StringComparison.Ordinal))
        {
            return new UnsupportedSegment($"'{inner}' is not a supported reference");
        }

        return new CallSegment(new FunctionCall(ClassName: null, receiverText, method, arguments));
    }

    /// <summary>
    /// Finds the last dot that is outside parentheses and quotes, which separates the last call from its receiver.
    /// </summary>
    private static int LastTopLevelDot(string text)
    {
        int depth = 0;
        bool quoted = false;
        int last = -1;
        for (int index = 0; index < text.Length; index++)
        {
            char current = text[index];
            if (current == Quote)
            {
                quoted = !quoted;
            }
            else if (!quoted && current == OpenParen)
            {
                depth++;
            }
            else if (!quoted && current == CloseParen)
            {
                depth--;
            }
            else if (!quoted && depth == 0 && current == '.')
            {
                last = index;
            }
        }

        return last;
    }

    private static bool IsName(string text)
    {
        if (text.Length == 0)
        {
            return false;
        }

        foreach (char character in text)
        {
            if (!char.IsAsciiLetterOrDigit(character) && character != '_')
            {
                return false;
            }
        }

        return true;
    }

    private static void FlushLiteral(StringBuilder literal, List<TemplateSegment> segments)
    {
        if (literal.Length > 0)
        {
            segments.Add(new LiteralSegment(literal.ToString()));
            literal.Clear();
        }
    }
}
