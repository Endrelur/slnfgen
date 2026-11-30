using SlnfGen.TestSupport;
namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Lists the Markdown documents of the repository that the documentation tests read.
/// </summary>
internal static class MarkdownDocuments
{
    private static readonly string[] RootDocumentNames = ["README.md", "CONTRIBUTING.md", "AGENTS.md", "CLAUDE.md"];

    /// <summary>
    /// Lists every document whose links are checked: the root documents and every file in the docs folder.
    /// </summary>
    /// <returns>The full paths of the documents.</returns>
    public static IReadOnlyList<string> LinkedDocumentPaths()
    {
        var paths = RootDocumentNames.Select(name => RepositoryFiles.PathOf(name)).ToList();
        paths.AddRange(DocsFolderPaths());
        return paths;
    }

    /// <summary>
    /// Lists the documents of the docs folder, sorted by name.
    /// </summary>
    /// <returns>The full paths of the Markdown files in the docs folder.</returns>
    public static IReadOnlyList<string> DocsFolderPaths()
    {
        string docsFolder = RepositoryFiles.PathOf("docs");
        return Directory.GetFiles(docsFolder, "*.md").OrderBy(path => path, StringComparer.Ordinal).ToList();
    }
}
