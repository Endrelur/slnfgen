using System.Collections.Concurrent;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Holds the slice of each imported file for each set of relevant names, so that the projects that share a set cut each file
/// once.
/// </summary>
internal sealed class SliceCache
{
    private readonly ConcurrentDictionary<RelevantNames, ConcurrentDictionary<ProjectDocument, IReadOnlyList<Statement>>> slices =
        new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Gets the slice of an imported file.
    /// </summary>
    /// <param name="document">The parsed file.</param>
    /// <param name="outline">The outline of the file.</param>
    /// <param name="names">The relevant names.</param>
    /// <param name="run">The run.</param>
    /// <returns>The statements of the slice, in document order.</returns>
    public IReadOnlyList<Statement> Of(ProjectDocument document, FileOutline outline, RelevantNames names, EvaluationRun run)
    {
        ConcurrentDictionary<ProjectDocument, IReadOnlyList<Statement>> byDocument = slices.GetOrAdd(
            names,
            _ => new ConcurrentDictionary<ProjectDocument, IReadOnlyList<Statement>>(ReferenceEqualityComparer.Instance));
        if (byDocument.TryGetValue(document, out IReadOnlyList<Statement>? known))
        {
            return known;
        }

        IReadOnlyList<Statement> sliced = new StatementSlicer(names, outline, run).Slice(document.Body);
        return byDocument.GetOrAdd(document, sliced);
    }
}
