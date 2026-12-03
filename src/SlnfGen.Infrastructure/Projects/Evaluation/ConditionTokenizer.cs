namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Splits the text of a condition into tokens. A text that is not in the supported grammar gives no tokens.
/// </summary>
internal static class ConditionTokenizer
{
    private const char QuoteMark = '\'';
    private const char DollarSign = '$';
    private const char AtSign = '@';
    private const char OpenParenthesis = '(';
    private const char CloseParenthesis = ')';
    private const char EqualsSign = '=';
    private const char BangMark = '!';
    private const char LessThan = '<';
    private const char GreaterThan = '>';
    private const string AndWord = "and";
    private const string OrWord = "or";

    /// <summary>
    /// Splits a condition into tokens.
    /// </summary>
    /// <param name="text">The condition text, as written in the attribute.</param>
    /// <returns>The tokens, ending with an End token, or null when the text has a construct the grammar does not know.</returns>
    public static List<ConditionToken>? Tokenize(string text)
    {
        List<ConditionToken> tokens = [];
        int position = 0;
        while (true)
        {
            while (position < text.Length && char.IsWhiteSpace(text[position]))
            {
                position++;
            }

            if (position >= text.Length)
            {
                tokens.Add(new ConditionToken(Kind: ConditionTokenKind.End, Text: string.Empty, Argument: null));
                return tokens;
            }

            if (!TryNext(text, ref position, tokens))
            {
                return null;
            }
        }
    }

    private static bool TryNext(string text, ref int position, List<ConditionToken> tokens)
    {
        return TryPunctuation(text, ref position, tokens)
            || TryQuotedOrReference(text, ref position, tokens)
            || AddWord(text, tokens, ref position);
    }

    private static bool TryPunctuation(string text, ref int position, List<ConditionToken> tokens)
    {
        char next = position + 1 < text.Length ? text[position + 1] : '\0';
        string? symbol = SymbolAt(text[position], next);
        if (symbol is null)
        {
            return false;
        }

        tokens.Add(new ConditionToken(Kind: KindOfSymbol(symbol), Text: symbol, Argument: null));
        position += symbol.Length;
        return true;
    }

    private static bool TryQuotedOrReference(string text, ref int position, List<ConditionToken> tokens)
    {
        char current = text[position];
        if (current == QuoteMark)
        {
            return AddQuoted(text, tokens, ref position);
        }

        bool referenceStart = current is DollarSign or AtSign
            && position + 1 < text.Length
            && text[position + 1] == OpenParenthesis;
        return referenceStart && AddBalanced(text, tokens, ref position);
    }

    private static string? SymbolAt(char current, char next)
    {
        return current switch
        {
            OpenParenthesis => "(",
            CloseParenthesis => ")",
            BangMark => next == EqualsSign ? "!=" : "!",
            EqualsSign => next == EqualsSign ? "==" : null,
            LessThan => next == EqualsSign ? "<=" : "<",
            GreaterThan => next == EqualsSign ? ">=" : ">",
            _ => null,
        };
    }

    private static ConditionTokenKind KindOfSymbol(string symbol)
    {
        return symbol switch
        {
            "(" => ConditionTokenKind.Open,
            ")" => ConditionTokenKind.Close,
            "!" => ConditionTokenKind.Not,
            _ => ConditionTokenKind.Comparison,
        };
    }

    private static bool AddQuoted(string text, List<ConditionToken> tokens, ref int position)
    {
        int end = QuotedEnd(text, position + 1);
        if (end < 0)
        {
            return false;
        }

        tokens.Add(new ConditionToken(Kind: ConditionTokenKind.Operand, Text: text[(position + 1)..end], Argument: null));
        position = end + 1;
        return true;
    }

    private static bool AddBalanced(string text, List<ConditionToken> tokens, ref int position)
    {
        int close = TemplateParser.FindClose(text, position + 1);
        if (close < 0)
        {
            return false;
        }

        tokens.Add(new ConditionToken(Kind: ConditionTokenKind.Operand, Text: text[position..(close + 1)], Argument: null));
        position = close + 1;
        return true;
    }

    private static bool AddWord(string text, List<ConditionToken> tokens, ref int position)
    {
        if (!IsWordStart(text[position]))
        {
            return false;
        }

        int end = position;
        while (end < text.Length && IsWordPart(text[end]))
        {
            end++;
        }

        string word = text[position..end];
        int afterWord = SkipSpaces(text, end);
        if (afterWord < text.Length && text[afterWord] == OpenParenthesis && !IsOperatorWord(word))
        {
            return AddCall(text, word, afterWord, tokens, ref position);
        }

        tokens.Add(new ConditionToken(Kind: KindOfWord(word), Text: word, Argument: null));
        position = end;
        return true;
    }

    private static bool AddCall(string text, string name, int openIndex, List<ConditionToken> tokens, ref int position)
    {
        int close = TemplateParser.FindClose(text, openIndex);
        if (close < 0)
        {
            return false;
        }

        tokens.Add(new ConditionToken(Kind: ConditionTokenKind.Call, Text: name, Argument: text[(openIndex + 1)..close]));
        position = close + 1;
        return true;
    }

    /// <summary>
    /// Tells the operators and and or apart from a function name: "or (" is the operator followed by a parenthesis, not a call.
    /// </summary>
    private static bool IsOperatorWord(string word)
    {
        return word.Equals(AndWord, StringComparison.OrdinalIgnoreCase) || word.Equals(OrWord, StringComparison.OrdinalIgnoreCase);
    }

    private static ConditionTokenKind KindOfWord(string word)
    {
        if (word.Equals(AndWord, StringComparison.OrdinalIgnoreCase))
        {
            return ConditionTokenKind.And;
        }

        return word.Equals(OrWord, StringComparison.OrdinalIgnoreCase) ? ConditionTokenKind.Or : ConditionTokenKind.Operand;
    }

    private static int QuotedEnd(string text, int start)
    {
        for (int index = start; index < text.Length; index++)
        {
            if (text[index] == DollarSign && index + 1 < text.Length && text[index + 1] == OpenParenthesis)
            {
                index = TemplateParser.FindClose(text, index + 1);
                if (index < 0)
                {
                    return -1;
                }

                continue;
            }

            if (text[index] == QuoteMark)
            {
                return index;
            }
        }

        return -1;
    }

    private static int SkipSpaces(string text, int position)
    {
        while (position < text.Length && text[position] == ' ')
        {
            position++;
        }

        return position;
    }

    private static bool IsWordStart(char character)
    {
        return char.IsAsciiLetterOrDigit(character) || character is '_' or '-' or '.';
    }

    private static bool IsWordPart(char character)
    {
        return char.IsAsciiLetterOrDigit(character) || character is '_' or '.' or '-';
    }
}
