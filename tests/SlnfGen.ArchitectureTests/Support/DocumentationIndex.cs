using System.Xml.Linq;

namespace SlnfGen.ArchitectureTests.Support;

/// <summary>
/// Answers, for a type or a member of a layer, how many entries of the layer's XML documentation file carry a summary. The
/// file is the one the compiler writes next to the assembly, so the answer is what a reader of the generated docs sees.
/// </summary>
internal sealed class DocumentationIndex
{
    private readonly ILookup<string, string> summariesByName;

    private DocumentationIndex(ILookup<string, string> summariesByName)
    {
        this.summariesByName = summariesByName;
    }

    /// <summary>
    /// Reads the documentation file of a layer.
    /// </summary>
    /// <param name="layer">The layer whose documentation file to read.</param>
    /// <returns>The index over the summaries of the layer.</returns>
    public static DocumentationIndex Of(LayerInfo layer)
    {
        var document = XDocument.Load(layer.DocumentationFilePath);
        IEnumerable<KeyValuePair<string, string>> entries = document
            .Descendants("member")
            .Select(member => new KeyValuePair<string, string>(
                key: DocumentationNames.WithoutParameters(member.Attribute("name")?.Value ?? string.Empty),
                value: (member.Element("summary")?.Value ?? string.Empty).Trim()));
        return new DocumentationIndex(entries.ToLookup(
            keySelector: entry => entry.Key,
            elementSelector: entry => entry.Value,
            comparer: StringComparer.Ordinal));
    }

    /// <summary>
    /// Counts the entries with the documentation name that have a non-empty summary. A member with overloads has one entry per
    /// overload, so a caller compares this count with the number of members that share the name.
    /// </summary>
    /// <param name="documentationName">The documentation name, as <see cref="DocumentationNames"/> builds it.</param>
    /// <returns>The number of entries with a non-empty summary.</returns>
    public int CountWithSummary(string documentationName)
    {
        return summariesByName[documentationName].Count(summary => summary.Length > 0);
    }
}
