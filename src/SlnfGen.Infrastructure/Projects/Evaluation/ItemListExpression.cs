namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Splits an Include, Exclude or Remove text that reads item lists into its parts at the semicolons that are outside
/// parentheses and quotes, so a list reference, a transform and a function argument each stay whole.
/// </summary>
internal static class ItemListExpression
{
    /// <summary>
    /// Splits a text into its parts.
    /// </summary>
    /// <param name="text">The text as written.</param>
    /// <returns>The non-empty parts, trimmed, in order.</returns>
    public static List<ListPart> Split(string text)
    {
        List<ListPart> parts = [];
        int depth = 0;
        bool quoted = false;
        int start = 0;
        for (int index = 0; index < text.Length; index++)
        {
            if (IsSeparator(text[index], ref depth, ref quoted))
            {
                AddPart(text[start..index].Trim(), parts);
                start = index + 1;
            }
        }

        AddPart(text[start..].Trim(), parts);
        return parts;
    }

    /// <summary>
    /// Tells whether a character is a semicolon outside parentheses and quotes, and tracks the parentheses and quotes.
    /// </summary>
    private static bool IsSeparator(char character, ref int depth, ref bool quoted)
    {
        if (character == '\'')
        {
            quoted = !quoted;
            return false;
        }

        if (quoted)
        {
            return false;
        }

        if (character == '(')
        {
            depth++;
        }
        else if (character == ')' && depth > 0)
        {
            depth--;
        }

        return character == ';' && depth == 0;
    }

    private static void AddPart(string part, List<ListPart> parts)
    {
        if (part.Length == 0)
        {
            return;
        }

        if (ItemListNames.TryParseReference(part, out string listName) && ItemListNames.IsListOfItems(listName))
        {
            parts.Add(new ListPart(part, listName, IsUndecided: false));
            return;
        }

        // A transform, a separator argument, or a list glued to other text is a list expression that is not evaluated.
        bool undecided = part.Contains(ItemListNames.ReferencePrefix, StringComparison.Ordinal);
        parts.Add(new ListPart(part, ListName: null, undecided));
    }
}
