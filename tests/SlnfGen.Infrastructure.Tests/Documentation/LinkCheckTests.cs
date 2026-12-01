using Shouldly;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Documentation;

/// <summary>
/// Checks that every relative link in the documentation points at a file that exists, and that every link with a fragment
/// points at a heading of that file. Web links are not checked.
/// </summary>
public sealed class LinkCheckTests
{
    /// <summary>
    /// Lists the documents whose links are checked.
    /// </summary>
    /// <returns>The file name of each document.</returns>
    public static TheoryData<string> LinkedDocuments()
    {
        var documents = new TheoryData<string>();
        foreach (string documentPath in MarkdownDocuments.LinkedDocumentPaths())
        {
            documents.Add(Path.GetRelativePath(RepositoryFiles.PathOf(), documentPath));
        }

        return documents;
    }

    [Fact]
    public void LinkedDocuments_IncludeTheRootDocumentsAndTheDocsFolder()
    {
        LinkedDocuments().Count.ShouldBeGreaterThanOrEqualTo(expected: 9);
    }

    [Theory]
    [MemberData(nameof(LinkedDocuments))]
    public void RelativeLinks_PointAtExistingFilesAndHeadings(string repositoryRelativePath)
    {
        string documentPath = RepositoryFiles.PathOf(repositoryRelativePath);
        string markdown = File.ReadAllText(documentPath);

        List<string> brokenLinks = [];
        foreach (string target in MarkdownText.RelativeLinkTargets(markdown))
        {
            string? problem = ProblemWithLink(documentPath, target);
            if (problem is not null)
            {
                brokenLinks.Add($"{target}: {problem}");
            }
        }

        brokenLinks.ShouldBeEmpty(customMessage: $"Broken links in {repositoryRelativePath}");
    }

    private static string? ProblemWithLink(string documentPath, string target)
    {
        int fragmentStart = target.IndexOf('#', StringComparison.Ordinal);
        string filePart = fragmentStart < 0 ? target : target[..fragmentStart];
        string fragment = fragmentStart < 0 ? string.Empty : target[(fragmentStart + 1)..];

        string targetPath = string.IsNullOrEmpty(filePart)
            ? documentPath
            : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(documentPath)!, filePart));

        if (!File.Exists(targetPath))
        {
            return "the file does not exist";
        }

        return fragment.Length == 0 || !targetPath.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
            ? null
            : HeadingProblem(targetPath, fragment);
    }

    private static string? HeadingProblem(string targetPath, string fragment)
    {
        IReadOnlySet<string> anchors = MarkdownText.HeadingAnchors(File.ReadAllText(targetPath));
        return anchors.Contains(fragment) ? null : "no heading with that anchor";
    }
}
