using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.TestSupport;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Reads what the slice comparison checks: the edges of a project with the slice, and with every property name relevant, and the
/// property definitions that the slice keeps of a file, compared with the definitions of the file in full.
/// </summary>
internal static class SliceReads
{
    /// <summary>
    /// Reads the edges of the project of a chain, followed through the evaluator.
    /// </summary>
    /// <param name="solutionFolder">The folder that holds the chain.</param>
    /// <param name="allPropertyNames">The names to treat as relevant in place of the chain's, or null to slice as a product run does.</param>
    /// <returns>The solution-relative edges, sorted.</returns>
    public static List<string> Edges(string solutionFolder, IReadOnlyList<string>? allPropertyNames)
    {
        var run = new EvaluationRun { AllPropertyNames = allPropertyNames?.ToArray() };
        var request = new ProjectReadRequest(
            SolutionDirectory: solutionFolder,
            Project: ProjectPath.From(SliceChains.Project),
            Properties: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
        ProjectReferences references = ResultAssertions.ValueOf(new ProjectReferenceReader(new ImportIndex(), run, followImports: true).Read(request));
        return references.Resolved.Select(path => path.Value).OrderBy(path => path, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Lists the property definitions of a file in full, and those that the slice keeps when every property name is relevant.
    /// </summary>
    /// <param name="path">The full path of the file.</param>
    /// <returns>The definitions in full, then the definitions the slice keeps, each in document order.</returns>
    public static (List<string> Full, List<string> Kept) Definitions(string path)
    {
        var run = new EvaluationRun();
        ProjectDocument document = ResultAssertions.ValueOf(run.Document(path));
        var outline = FileOutline.Of(document.Body, run.SourceOf(path), run);
        var all = new RelevantNames(new HashSet<string>(SliceChains.PropertyNames, StringComparer.OrdinalIgnoreCase));
        IReadOnlyList<Statement> kept = new StatementSlicer(all, outline, run).Slice(document.Body);
        return (Flatten(document.Body), Flatten(kept));
    }

    /// <summary>
    /// Lists the property definitions of statements in document order, including those inside blocks and Choose branches.
    /// </summary>
    private static List<string> Flatten(IEnumerable<Statement> statements)
    {
        var definitions = new List<string>();
        foreach (Statement statement in statements)
        {
            switch (statement)
            {
                case PropertyStatement property:
                    definitions.Add(property.Name + "=" + property.ValueText);
                    break;
                case BlockStatement block:
                    definitions.AddRange(Flatten(block.Body));
                    break;
                case ChooseStatement choose:
                    foreach (Branch branch in choose.Whens)
                    {
                        definitions.AddRange(Flatten(branch.Body));
                    }

                    if (choose.Otherwise is not null)
                    {
                        definitions.AddRange(Flatten(choose.Otherwise));
                    }

                    break;
            }
        }

        return definitions;
    }
}
