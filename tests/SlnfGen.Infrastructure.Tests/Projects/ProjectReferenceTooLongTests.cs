using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects;

/// <summary>
/// Checks that a reference longer than the followed limit after expansion is reported as unresolved with the kind TooLong,
/// that it adds no edge, and that the text kept for the user is shortened.
/// </summary>
public sealed class ProjectReferenceTooLongTests : IDisposable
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
    public void Read_PropertyExpandingPastTheLimit_IsUnresolvedAsTooLongAndAddsNoEdge()
    {
        WriteApp(ProjectXml.Reference("$(Huge)\\Lib\\Lib.csproj"));
        Dictionary<string, string> properties = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Huge"] = new('a', 5000),
        };

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj", properties));

        references.Resolved.ShouldBeEmpty();
        UnresolvedReference skipped = references.Unresolved.Single();
        skipped.Kind.ShouldBe(UnresolvedReferenceKind.TooLong);
        skipped.Reason.ShouldContain("4096");
        skipped.Line.ShouldBe(3);
    }

    [Fact]
    public void Read_TooLongReference_KeepsOnlyTheShortenedText()
    {
        WriteApp(ProjectXml.Reference(new string('x', 5000) + ".csproj"));

        UnresolvedReference skipped = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj")).Unresolved.Single();

        skipped.Kind.ShouldBe(UnresolvedReferenceKind.TooLong);
        skipped.Include.Length.ShouldBe(ReferenceText.MaxEchoLength);
        skipped.Include.ShouldEndWith("...");
    }

    private void WriteApp(string reference)
    {
        solution.WriteText("App/App.csproj", ProjectXml.Document(reference));
    }
}
