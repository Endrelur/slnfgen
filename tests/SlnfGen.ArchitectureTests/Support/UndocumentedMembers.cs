namespace SlnfGen.ArchitectureTests.Support;

/// <summary>
/// Finds the public members of a type whose documentation name has fewer summaries than members. A name shared by overloads
/// is one group, so a single undocumented overload is reported.
/// </summary>
internal static class UndocumentedMembers
{
    /// <summary>
    /// Lists the documentation names of the public members of a type that lack a summary.
    /// </summary>
    /// <param name="type">The type whose public members to check.</param>
    /// <param name="documentation">The summaries of the layer that declares the type.</param>
    /// <returns>One description per group that is not fully documented.</returns>
    public static IEnumerable<string> Of(Type type, DocumentationIndex documentation)
    {
        return PublicMembers.AuthoredOn(type)
            .Select(member => DocumentationNames.OfMember(type, member))
            .OfType<string>()
            .GroupBy(documentationName => documentationName, StringComparer.Ordinal)
            .Where(group => documentation.CountWithSummary(group.Key) != group.Count())
            .Select(group => DescribeMismatch(group.Key, group.Count(), documentation.CountWithSummary(group.Key)));
    }

    private static string DescribeMismatch(string documentationName, int memberCount, int documentedCount)
    {
        return $"{documentationName} ({memberCount} member(s), {documentedCount} with a summary)";
    }
}
