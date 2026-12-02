using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Application.Solutions;

/// <summary>
/// Collects the evaluation references of one solution and writes them as summary findings: one GEN006 per file that has
/// undecidable constructs, and one GEN007 for all undefined properties. A single item keeps its own message.
/// </summary>
internal sealed class ImportFindingAggregator
{
    private const int NamesInMessage = 10;

    private readonly Dictionary<string, UnresolvedReference> undefinedProperties = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<UnresolvedReference>> undecidedByFile = new(StringComparer.Ordinal);
    private readonly List<string> undecidedFiles = [];
    private readonly HashSet<UnresolvedReference> seenUndecided = [];

    /// <summary>
    /// Adds one reference. The first use of a property is kept, and each distinct construct of a file is counted once.
    /// </summary>
    /// <param name="reference">The reference, as the reader reports it.</param>
    public void Add(UnresolvedReference reference)
    {
        if (reference.Kind == UnresolvedReferenceKind.UndefinedPropertyEmpty)
        {
            undefinedProperties.TryAdd(reference.Include, reference);
            return;
        }

        if (!seenUndecided.Add(reference))
        {
            return;
        }

        if (!undecidedByFile.TryGetValue(reference.Include, out List<UnresolvedReference>? items))
        {
            items = [];
            undecidedByFile.Add(reference.Include, items);
            undecidedFiles.Add(reference.Include);
        }

        items.Add(reference);
    }

    /// <summary>
    /// Appends the summary findings: GEN006 per file in the order the files were first seen, then one GEN007.
    /// </summary>
    /// <param name="findings">The list that receives the findings.</param>
    public void AddFindings(List<Finding> findings)
    {
        foreach (string file in undecidedFiles)
        {
            findings.Add(UndecidedFileFinding(undecidedByFile[file]));
        }

        if (undefinedProperties.Count > 0)
        {
            findings.Add(UndefinedPropertiesFinding());
        }
    }

    private static Finding UndecidedFileFinding(List<UnresolvedReference> items)
    {
        if (items.Count == 1)
        {
            return SolutionFindings.ImportWarning(items[0]);
        }

        List<UnresolvedReference> sorted = [.. items.OrderBy(item => item.Line).ThenBy(item => item.Reason, StringComparer.Ordinal)];
        UnresolvedReference first = sorted[0];
        string firstLine = first.Line > 0 ? $"the first at line {first.Line}: " : "the first: ";
        Finding template = SolutionFindings.ImportWarning(first);
        return template with
        {
            Message = $"In '{ReferenceText.Shorten(first.Include)}': {items.Count} constructs could not be decided, "
                + $"{firstLine}{TrimPeriod(first.Reason)}.",
            Details = [.. sorted.Select(item => item.Line > 0
                ? $"line {item.Line}: {TrimPeriod(item.Reason)}"
                : TrimPeriod(item.Reason))],
        };
    }

    private Finding UndefinedPropertiesFinding()
    {
        List<string> names = [.. undefinedProperties.Keys.OrderBy(name => name, StringComparer.Ordinal)];
        if (names.Count == 1)
        {
            return SolutionFindings.ImportWarning(undefinedProperties[names[0]]);
        }

        string shown = string.Join(", ", names.Take(NamesInMessage));
        string more = names.Count > NamesInMessage ? $", and {names.Count - NamesInMessage} more" : string.Empty;
        Finding template = SolutionFindings.ImportWarning(undefinedProperties[names[0]]);
        return template with
        {
            Message = $"{names.Count} properties are not defined, so they count as empty: {shown}{more}.",
            Details = [.. names.Select(name => $"{name}: {undefinedProperties[name].Reason}")],
        };
    }

    private static string TrimPeriod(string text)
    {
        return text.TrimEnd('.');
    }
}
