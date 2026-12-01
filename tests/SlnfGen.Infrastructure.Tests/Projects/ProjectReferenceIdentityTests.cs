using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects;

/// <summary>
/// Checks which project references count as the same project and in what order the resolved list is returned, and that
/// a large project file is read completely.
/// </summary>
public sealed class ProjectReferenceIdentityTests : IDisposable
{
    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public void Read_SameFileNameInDifferentFolders_AreDifferentProjects()
    {
        WriteProject("App/App.csproj", ProjectXml.Document(
            ProjectXml.Reference("..\\A\\Util\\Util.csproj"),
            ProjectXml.Reference("..\\B\\Util\\Util.csproj")));

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj"));

        ProjectReads.TextOf(references.Resolved).ShouldBe(["A/Util/Util.csproj", "B/Util/Util.csproj"]);
    }

    [Fact]
    public void Read_SameProjectWithDifferentCase_IsListedOnce()
    {
        WriteProject("App/App.csproj", ProjectXml.Document(
            ProjectXml.Reference("..\\lib\\LIB.csproj"),
            ProjectXml.Reference("..\\Lib\\Lib.csproj")));

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj"));

        references.Resolved.Count.ShouldBe(1);
        references.Resolved[0].ShouldBe(ProjectPath.From("Lib/Lib.csproj"));
    }

    [Fact]
    public void Read_RepeatedReferences_AreListedOnceInFirstSeenOrder()
    {
        WriteProject("App/App.csproj", ProjectXml.Document(
            ProjectXml.Reference("..\\B\\B.csproj"),
            ProjectXml.Reference("..\\A\\A.csproj"),
            ProjectXml.Reference("..\\B\\B.csproj")));

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj"));

        ProjectReads.TextOf(references.Resolved).ShouldBe(["B/B.csproj", "A/A.csproj"]);
    }

    [Fact]
    public void Read_ManyReferences_ReadsEveryTarget()
    {
        const int referenceCount = 5000;
        string[] references = Enumerable.Range(0, referenceCount)
            .Select(index => ProjectXml.Reference($"..\\P{index}\\P{index}.csproj"))
            .ToArray();
        WriteProject("App/App.csproj", ProjectXml.Document(references));

        ProjectReferences result = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj"));

        result.Resolved.Count.ShouldBe(referenceCount);
        ProjectReads.TextOf(result.Resolved)[^1].ShouldBe($"P{referenceCount - 1}/P{referenceCount - 1}.csproj");
    }

    private void WriteProject(string relativePath, string content)
    {
        solution.WriteText(relativePath, content);
    }
}
