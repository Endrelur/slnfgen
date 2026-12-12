namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Parses a condition into a tree. The precedence is MSBuild's: not binds tightest, then and, then or, and parentheses group.
/// A text outside the grammar parses to a condition that is unknown, with the reason.
/// </summary>
/// <param name="tokens">The tokens of the condition, ending with an End token.</param>
internal sealed class ConditionParser(List<ConditionToken> tokens)
{
    private const string Exists = "Exists";
    private const string HasTrailingSlash = "HasTrailingSlash";
    private const string UnsupportedText = "the condition is not in the supported grammar";
    private int position;

    /// <summary>
    /// Parses the text of a condition.
    /// </summary>
    /// <param name="text">The condition as written.</param>
    /// <returns>The parsed condition.</returns>
    public static ConditionNode Parse(string text)
    {
        List<ConditionToken>? tokens = ConditionTokenizer.Tokenize(text);
        if (tokens is null)
        {
            return new ConstantCondition(Verdict.Unknown(UnsupportedText));
        }

        ConditionParser parser = new(tokens);
        ConditionNode? node = parser.ParseOr();
        if (node is null || parser.Current.Kind != ConditionTokenKind.End)
        {
            return new ConstantCondition(Verdict.Unknown(UnsupportedText));
        }

        return node;
    }

    private ConditionToken Current => tokens[position];

    private ConditionNode? ParseOr()
    {
        ConditionNode? left = ParseAnd();
        while (left is not null && Current.Kind == ConditionTokenKind.Or)
        {
            position++;
            ConditionNode? right = ParseAnd();
            left = right is null ? null : new DisjunctionCondition(left, right);
        }

        return left;
    }

    private ConditionNode? ParseAnd()
    {
        ConditionNode? left = ParseNot();
        while (left is not null && Current.Kind == ConditionTokenKind.And)
        {
            position++;
            ConditionNode? right = ParseNot();
            left = right is null ? null : new ConjunctionCondition(left, right);
        }

        return left;
    }

    private ConditionNode? ParseNot()
    {
        if (Current.Kind != ConditionTokenKind.Not)
        {
            return ParsePrimary();
        }

        position++;
        ConditionNode? operand = ParseNot();
        return operand is null ? null : new NegatedCondition(operand);
    }

    private ConditionNode? ParsePrimary()
    {
        ConditionToken token = Current;
        switch (token.Kind)
        {
            case ConditionTokenKind.Open:
                return ParseGroup();
            case ConditionTokenKind.Call:
                position++;
                return CallOf(token);
            case ConditionTokenKind.Operand:
                position++;
                return ParseOperandTail(TemplateParser.Parse(token.Text));
            default:
                return null;
        }
    }

    private ConditionNode? ParseGroup()
    {
        position++;
        ConditionNode? inner = ParseOr();
        if (inner is null || Current.Kind != ConditionTokenKind.Close)
        {
            return null;
        }

        position++;
        return inner;
    }

    private ConditionNode? ParseOperandTail(Template left)
    {
        if (Current.Kind != ConditionTokenKind.Comparison)
        {
            return new BooleanCondition(left);
        }

        ComparisonOperator? comparison = ComparisonOf(Current.Text);
        if (comparison is null || tokens[position + 1].Kind != ConditionTokenKind.Operand)
        {
            return null;
        }

        Template right = TemplateParser.Parse(tokens[position + 1].Text);
        position += 2;
        return new ComparisonCondition(comparison.Value, left, right);
    }

    private static ConditionNode CallOf(ConditionToken token)
    {
        Template argument = TemplateParser.ArgumentOf(token.Argument ?? string.Empty);
        if (token.Text.Equals(Exists, StringComparison.OrdinalIgnoreCase))
        {
            return new ExistsCondition(argument);
        }

        if (token.Text.Equals(HasTrailingSlash, StringComparison.OrdinalIgnoreCase))
        {
            return new HasTrailingSlashCondition(argument);
        }

        return new ConstantCondition(Verdict.Unknown($"the function '{token.Text}' is not supported"));
    }

    private static ComparisonOperator? ComparisonOf(string symbol)
    {
        return symbol switch
        {
            "==" => ComparisonOperator.Equal,
            "!=" => ComparisonOperator.NotEqual,
            "<" => ComparisonOperator.Less,
            "<=" => ComparisonOperator.LessOrEqual,
            ">" => ComparisonOperator.Greater,
            ">=" => ComparisonOperator.GreaterOrEqual,
            _ => null,
        };
    }
}
