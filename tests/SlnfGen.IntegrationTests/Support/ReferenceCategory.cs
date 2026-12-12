namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// Sorts the GEN002 findings into the kinds of reference that the tool cannot resolve, so that each kind can be compared with
/// the oracle's count of the same kind.
/// </summary>
internal static class ReferenceCategory
{
    /// <summary>
    /// An Import element whose file is named but not scanned.
    /// </summary>
    public const string Import = "import";

    /// <summary>
    /// A ProjectReference whose Condition is ignored.
    /// </summary>
    public const string Conditioned = "conditioned";

    /// <summary>
    /// A ProjectReference whose Include has a wildcard.
    /// </summary>
    public const string Wildcard = "wildcard";

    /// <summary>
    /// A ProjectReference whose Include has an item transform.
    /// </summary>
    public const string Transform = "transform";

    /// <summary>
    /// A ProjectReference whose Include uses a property with no value.
    /// </summary>
    public const string UndefinedProperty = "undefinedProperty";

    /// <summary>
    /// A ProjectReference with Update or Remove, which the reader does not apply.
    /// </summary>
    public const string UpdateOrRemove = "updateOrRemove";

    /// <summary>
    /// A ProjectReference with neither Include, Update nor Remove.
    /// </summary>
    public const string MissingInclude = "missingInclude";

    /// <summary>
    /// A wildcard that matches no file on disk, which is information and not a warning.
    /// </summary>
    public const string NoMatch = "noMatch";

    /// <summary>
    /// A GEN002 finding whose message matches none of the known kinds.
    /// </summary>
    public const string Unclassified = "unclassified";

    private static readonly (string Phrase, string Category)[] Phrases =
    [
        ("imported file is not scanned", Import),
        ("Condition that is not evaluated", Conditioned),
        ("wildcards are not expanded", Wildcard),
        ("item transforms are not evaluated", Transform),
        ("is not defined", UndefinedProperty),
        ("Update and Remove items are not applied", UpdateOrRemove),
        ("has no Include attribute", MissingInclude),
        ("no file matches the wildcard", NoMatch),
    ];

    /// <summary>
    /// Counts the GEN002 findings of a report by kind. Every kind is present, with zero when the report has none.
    /// </summary>
    /// <param name="report">The report of a generate run.</param>
    /// <returns>The count of each kind, keyed by kind name.</returns>
    public static IReadOnlyDictionary<string, int> CountUnresolvedReferences(GenerateReport report)
    {
        var counts = Phrases.Select(entry => entry.Category)
            .Append(Unclassified)
            .ToDictionary(category => category, _ => 0, StringComparer.Ordinal);
        foreach (FindingEntry finding in report.FindingsWithId("GEN002"))
        {
            counts[CategoryOf(finding.Message)]++;
        }

        return counts;
    }

    private static string CategoryOf(string message)
    {
        foreach ((string phrase, string category) in Phrases)
        {
            if (message.Contains(phrase, StringComparison.Ordinal))
            {
                return category;
            }
        }

        return Unclassified;
    }
}
