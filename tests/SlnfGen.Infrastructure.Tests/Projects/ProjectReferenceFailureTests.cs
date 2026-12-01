using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects;

/// <summary>
/// Checks that a project file that is missing, malformed or empty fails with a project-unreadable error that names the
/// file, and that a byte order mark is accepted.
/// </summary>
public sealed class ProjectReferenceFailureTests : IDisposable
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
    public void Read_MissingProjectFile_FailsWithProjectUnreadable()
    {
        Error error = ResultAssertions.ErrorOf(ProjectReads.Read(solution, "App/Missing.csproj"));

        error.Code.ShouldBe(ErrorCode.ProjectUnreadable);
        error.Path.ShouldBeSamePathAs(solution.PathOf("App/Missing.csproj"));
    }

    [Fact]
    public void Read_MalformedXml_FailsWithProjectUnreadableAndTheLine()
    {
        solution.WriteText("App/App.csproj", "<Project>\n  <ItemGroup>\n</Project>\n");

        Error error = ResultAssertions.ErrorOf(ProjectReads.Read(solution, "App/App.csproj"));

        error.Code.ShouldBe(ErrorCode.ProjectUnreadable);
        error.Path.ShouldBeSamePathAs(solution.PathOf("App/App.csproj"));
        error.Message.ShouldContain("Line");
    }

    [Fact]
    public void Read_DocumentTypeDeclaration_FailsWithProjectUnreadable()
    {
        solution.WriteText("App/App.csproj", "<!DOCTYPE Project [ <!ENTITY x \"y\"> ]>\n<Project />\n");

        Error error = ResultAssertions.ErrorOf(ProjectReads.Read(solution, "App/App.csproj"));

        error.Code.ShouldBe(ErrorCode.ProjectUnreadable);
    }

    [Fact]
    public void Read_EmptyFile_FailsWithProjectUnreadable()
    {
        solution.WriteText("App/App.csproj", string.Empty);

        Error error = ResultAssertions.ErrorOf(ProjectReads.Read(solution, "App/App.csproj"));

        error.Code.ShouldBe(ErrorCode.ProjectUnreadable);
    }

    [Fact]
    public void Read_Utf8ByteOrderMark_ReadsTheReferences()
    {
        solution.WriteWithByteOrderMark("App/App.csproj", ProjectXml.Document(ProjectXml.Reference("..\\Lib\\Lib.csproj")));

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj"));

        ProjectReads.TextOf(references.Resolved).ShouldBe(["Lib/Lib.csproj"]);
    }
}
