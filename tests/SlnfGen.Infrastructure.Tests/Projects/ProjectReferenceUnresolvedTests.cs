using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects;

/// <summary>
/// Checks that every reference the reader cannot resolve is reported with its reason, and that such a reference never
/// becomes an edge.
/// </summary>
public sealed class ProjectReferenceUnresolvedTests : IDisposable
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
    public void Read_UndefinedProperty_IsUnresolvedAndAddsNoEdge()
    {
        WriteApp(ProjectXml.Reference("$(Foo)\\Lib\\Lib.csproj"));

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj"));

        references.Resolved.ShouldBeEmpty();
        references.Unresolved.ShouldBe([
            new UnresolvedReference(Include: "$(Foo)\\Lib\\Lib.csproj", Reason: "property 'Foo' is not defined", Kind: UnresolvedReferenceKind.UndefinedProperty, Line: 3),
        ]);
    }

    [Fact]
    public void Read_ItemTransform_IsUnresolved()
    {
        WriteApp(ProjectXml.Reference("@(OtherProjects->'%(FullPath)')"));

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj"));

        references.Resolved.ShouldBeEmpty();
        references.Unresolved.ShouldBe([
            new UnresolvedReference(
                Include: "@(OtherProjects->'%(FullPath)')",
                Reason: "item transforms are not evaluated", Kind: UnresolvedReferenceKind.ItemTransform, Line: 3),
        ]);
    }

    [Theory]
    [InlineData("..\\*\\*.csproj")]
    [InlineData("..\\Lib?\\Lib.csproj")]
    public void Read_Wildcard_IsUnresolved(string include)
    {
        WriteApp(ProjectXml.Reference(include));

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj"));

        references.Resolved.ShouldBeEmpty();
        references.Unresolved.ShouldBe([new UnresolvedReference(Include: include, Reason: "wildcards are not expanded", Kind: UnresolvedReferenceKind.Wildcard, Line: 3)]);
    }

    [Fact]
    public void Read_UpdateOnlyReference_AddsNoEdgeAndIsReported()
    {
        WriteApp("    <ProjectReference Update=\"..\\Lib\\Lib.csproj\" />");

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj"));

        references.Resolved.ShouldBeEmpty();
        references.Unresolved.ShouldBe([
            new UnresolvedReference(Include: "..\\Lib\\Lib.csproj", Reason: "Update and Remove items are not applied", Kind: UnresolvedReferenceKind.UpdateOrRemove, Line: 3),
        ]);
    }

    [Fact]
    public void Read_RemoveOnlyReference_IsReported()
    {
        WriteApp("    <ProjectReference Remove=\"..\\Lib\\Lib.csproj\" />");

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj"));

        references.Resolved.ShouldBeEmpty();
        references.Unresolved.ShouldBe([
            new UnresolvedReference(Include: "..\\Lib\\Lib.csproj", Reason: "Update and Remove items are not applied", Kind: UnresolvedReferenceKind.UpdateOrRemove, Line: 3),
        ]);
    }

    [Fact]
    public void Read_ReferenceWithCondition_IsResolvedAndAlsoReported()
    {
        WriteApp("    <ProjectReference Include=\"..\\Lib\\Lib.csproj\" Condition=\"'$(Configuration)' == 'Debug'\" />");

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj"));

        ProjectReads.TextOf(references.Resolved).ShouldBe(["Lib/Lib.csproj"]);
        references.Unresolved.ShouldBe([
            new UnresolvedReference(Include: "..\\Lib\\Lib.csproj", Reason: "has a Condition that is not evaluated", Kind: UnresolvedReferenceKind.Condition, Line: 3),
        ]);
    }

    [Fact]
    public void Read_ImportElement_IsReportedAndItsReferencesAreReportedButNotFollowed()
    {
        solution.WriteText("Shared/shared.props", ProjectXml.Document(ProjectXml.Reference("..\\Hidden\\Hidden.csproj")));
        WriteApp("    <Import Project=\"..\\Shared\\shared.props\" />");

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj"));

        references.Resolved.ShouldBeEmpty();
        references.Unresolved.ShouldBe([
            new UnresolvedReference(
                Include: "..\\Shared\\shared.props",
                Reason: "imported file is not scanned for references", Kind: UnresolvedReferenceKind.Import, Line: 3),
            new UnresolvedReference(
                Include: "Shared/shared.props",
                Reason: "has 1 ProjectReference element(s) outside a Target",
                Kind: UnresolvedReferenceKind.UnfollowedImportReference, Line: 3),
        ]);
    }

    [Fact]
    public void Read_ReferenceWithoutAnyIncludeOrUpdate_IsReported()
    {
        WriteApp("    <ProjectReference />");

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj"));

        references.Resolved.ShouldBeEmpty();
        references.Unresolved.Single().Kind.ShouldBe(UnresolvedReferenceKind.MissingInclude);
    }

    [Fact]
    public void Read_EmptyInclude_IsReported()
    {
        WriteApp(ProjectXml.Reference(string.Empty));

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj"));

        references.Resolved.ShouldBeEmpty();
        references.Unresolved.Single().Kind.ShouldBe(UnresolvedReferenceKind.MissingInclude);
    }

    [Fact]
    public void Read_UnresolvedReferenceOnALaterLine_ReportsItsLine()
    {
        solution.WriteText(
            "App/App.csproj",
            ProjectXml.Document(ProjectXml.Reference("Ok\\Ok.csproj"), ProjectXml.Reference("$(Foo)\\Lib\\Lib.csproj")));

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj"));

        references.Unresolved.Single().Line.ShouldBe(4);
    }

    private void WriteApp(string element)
    {
        solution.WriteText("App/App.csproj", ProjectXml.Document(element));
    }
}
