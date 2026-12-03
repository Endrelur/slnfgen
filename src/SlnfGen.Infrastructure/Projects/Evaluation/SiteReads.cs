namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Lists the property names that a statement of the slice reads: its own condition and texts, and the conditions around it. An
/// item list that an item reads is listed under its closure name, so the items of that list become relevant.
/// </summary>
internal static class SiteReads
{
    /// <summary>
    /// Adds the names that a site reads.
    /// </summary>
    /// <param name="site">The statement with the conditions around it.</param>
    /// <param name="expressions">The parsed texts of the run.</param>
    /// <param name="into">The list that receives the names.</param>
    public static void Add(OutlineSite site, ExpressionCache expressions, List<string> into)
    {
        foreach (string condition in site.Trail)
        {
            expressions.Condition(condition)!.AddReadNames(into);
        }

        switch (site.Statement)
        {
            case PropertyStatement property:
                AddCondition(property.ConditionText, expressions, into);
                into.AddRange(expressions.Template(property.ValueText).ReadNames);
                break;
            case ItemStatement item:
                AddCondition(item.ConditionText, expressions, into);
                AddText(item.ValueText, expressions, into);
                AddText(item.ExcludeText, expressions, into);
                ItemListNames.AddListNamesOf(item.ItemName is not null || item.Action == ItemAction.Include ? item.ValueText : null, into);
                ItemListNames.AddListNamesOf(item.ExcludeText, into);
                break;
            case ImportStatement import:
                AddCondition(import.ConditionText, expressions, into);
                into.AddRange(expressions.Template(import.ProjectText).ReadNames);
                break;
        }
    }

    private static void AddCondition(string? text, ExpressionCache expressions, List<string> into)
    {
        expressions.Condition(text)?.AddReadNames(into);
    }

    private static void AddText(string? text, ExpressionCache expressions, List<string> into)
    {
        if (text is not null)
        {
            into.AddRange(expressions.Template(text).ReadNames);
        }
    }
}
