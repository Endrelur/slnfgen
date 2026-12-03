using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the condition grammar through the references it guards: a true condition keeps the edge, a false one drops it
/// without a finding, and an undecidable one keeps the edge and reports it.
/// </summary>
public sealed class ConditionEvaluationTests : IDisposable
{
    private const string ProjectPath = "src/A/A.csproj";

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public void Equality_IsCaseInsensitive()
    {
        WriteProject("<Flag>ABC</Flag>", "<ProjectReference Include=\"X.csproj\" Condition=\"'$(Flag)' == 'abc'\" />");

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/X.csproj"]);
    }

    [Fact]
    public void Inequality_IsCaseInsensitive()
    {
        WriteProject("<Flag>ABC</Flag>", "<ProjectReference Include=\"X.csproj\" Condition=\"'$(Flag)' != 'abc'\" />");

        Edges(Read(solution, ProjectPath)).ShouldBeEmpty();
    }

    [Fact]
    public void And_BindsTighterThanOr()
    {
        WriteProject(string.Empty, "<ProjectReference Include=\"X.csproj\" Condition=\"'1' == '1' or '1' == '2' and '3' == '4'\" />");

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/X.csproj"]);
    }

    [Fact]
    public void And_BindsTighterThanOr_WhenTheAndIsSecond()
    {
        // (false or (true and false)) is false. A parser that binds the pair from the left, or that reads and as or, keeps the edge.
        WriteProject(string.Empty, "<ProjectReference Include=\"X.csproj\" Condition=\"'1' == '2' or '1' == '1' and '3' == '4'\" />");

        Edges(Read(solution, ProjectPath)).ShouldBeEmpty();
    }

    [Fact]
    public void And_BindsTighterThanOr_WhenTheAndIsFirst()
    {
        // ((true and false) or true) is true: the or is taken from the right operand, and the and is not read as or.
        WriteProject(string.Empty, "<ProjectReference Include=\"X.csproj\" Condition=\"'1' == '1' and '3' == '4' or '1' == '1'\" />");

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/X.csproj"]);
    }

    [Fact]
    public void Comparison_IsNumericOnlyWhenBothSidesParse()
    {
        WriteProject(string.Empty, """
            <ProjectReference Include="Lower.csproj" Condition="'1.10' &gt; '1.9'" />
            <ProjectReference Include="Higher.csproj" Condition="'10' &gt; '9'" />
            """);

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/Higher.csproj"]);
    }

    [Fact]
    public void Exists_InAnItemGroup_IsRelativeToTheProjectDirectory()
    {
        solution.WriteText("marker.txt", "x");
        WriteProject(string.Empty, """
            <ProjectReference Include="Root.csproj" Condition="Exists('marker.txt')" />
            <ProjectReference Include="Own.csproj" Condition="Exists('A.csproj')" />
            """);

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/Own.csproj"]);
    }

    [Fact]
    public void Exists_InAPropertyGroupOfAnImportedFile_IsRelativeToThatFile()
    {
        solution.WriteText("marker.txt", "x");
        solution.WriteText("Directory.Build.targets", PlainFile("""
            <PropertyGroup Condition="Exists('marker.txt')"><Found>yes</Found></PropertyGroup>
            """));
        WriteProject(string.Empty, "<ProjectReference Include=\"Found.csproj\" Condition=\"'$(Found)' == 'yes'\" />");

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/Found.csproj"]);
    }

    [Fact]
    public void HasTrailingSlash_IsTrueOnlyWhenTheValueEndsInASlash()
    {
        WriteProject("<Dir>Sub/</Dir><Plain>Sub</Plain>", """
            <ProjectReference Include="Yes.csproj" Condition="HasTrailingSlash('$(Dir)')" />
            <ProjectReference Include="No.csproj" Condition="HasTrailingSlash('$(Plain)')" />
            """);

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/Yes.csproj"]);
    }

    [Fact]
    public void BareProperty_IsABooleanWhenItHoldsTrueOrFalse()
    {
        WriteProject("<Flag>true</Flag><Off>false</Off>", """
            <ProjectReference Include="On.csproj" Condition="$(Flag)" />
            <ProjectReference Include="Off.csproj" Condition="$(Off)" />
            """);

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/On.csproj"]);
    }

    [Fact]
    public void BareEmptyProperty_IsFalse_AndAddsNoUnknownCondition()
    {
        WriteProject(string.Empty, """
            <ProjectReference Include="Off.csproj" Condition=" $(IsTestProject) " />
            """);

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeEmpty();
        Findings(references, UnresolvedReferenceKind.UnknownCondition).ShouldBeEmpty();
    }

    [Fact]
    public void UnknownCondition_KeepsTheEdgeAndReportsTheFunction()
    {
        solution.WriteText(ProjectPath, SdkProject("""
            <ItemGroup Condition="$([MSBuild]::VersionGreaterThanOrEquals('1', '2'))">
              <ProjectReference Include="Kept.csproj" />
            </ItemGroup>
            """));

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeSamePathsAs(["src/A/Kept.csproj"]);
        List<UnresolvedReference> notes = Findings(references, UnresolvedReferenceKind.UnknownCondition);
        notes.ShouldNotBeEmpty();
        notes.All(note => note.Reason.Contains("VersionGreaterThanOrEquals", StringComparison.Ordinal)).ShouldBeTrue();
    }

    [Fact]
    public void FalseCondition_DropsTheEdgeWithoutAFinding()
    {
        WriteProject(string.Empty, "<ProjectReference Include=\"Gone.csproj\" Condition=\"'a' == 'b'\" />");

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeEmpty();
        references.Unresolved.Where(reference => reference.Kind != UnresolvedReferenceKind.UndefinedPropertyEmpty).ShouldBeEmpty();
    }

    [Fact]
    public void OrBeforeAParenthesis_IsAnOperator_AndTheTrueBranchKeepsTheEdge()
    {
        // Scenario 32: "or (" is the operator, not a call of a function named or. 0.2.0 read it as a call and reported the condition
        // as not in the supported grammar (O4, OrchardCore Commons.props).
        WriteProject(string.Empty, "<ProjectReference Include=\"X.csproj\" Condition=\"'a' == 'b' or ('x' == 'x')\" />");

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeSamePathsAs(["src/A/X.csproj"]);
        references.Unresolved.Where(reference => reference.Kind != UnresolvedReferenceKind.UndefinedPropertyEmpty).ShouldBeEmpty();
    }

    [Fact]
    public void OrWithoutASpaceBeforeAParenthesis_IsAnOperator_AndTheFalseBranchDropsTheEdge()
    {
        // Scenario 32, the second form: 'a' == 'b' or('x' == 'y') is false, and it is not in the grammar error either.
        WriteProject(string.Empty, "<ProjectReference Include=\"Plain.csproj\" Condition=\"'a' == 'b' or('x' == 'y')\" />");

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeEmpty();
        references.Unresolved.Where(reference => reference.Kind != UnresolvedReferenceKind.UndefinedPropertyEmpty).ShouldBeEmpty();
    }

    [Fact]
    public void AndBeforeAParenthesis_IsAConjunction()
    {
        // Scenario 32: x and (y) parses as a conjunction. The first operand is true, the second false, so the edge is dropped.
        WriteProject(string.Empty, "<ProjectReference Include=\"Gone.csproj\" Condition=\"'x' == 'x' and ('y' == 'z')\" />\n"
            + "<ProjectReference Include=\"Kept.csproj\" Condition=\"'x' == 'x' and('y' == 'y')\" />");

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeSamePathsAs(["src/A/Kept.csproj"]);
        references.Unresolved.Where(reference => reference.Kind != UnresolvedReferenceKind.UndefinedPropertyEmpty).ShouldBeEmpty();
    }

    [Fact]
    public void AWordOtherThanAndOr_BeforeAParenthesis_IsStillACall()
    {
        // Scenario 33: Exists (...) with a space is a call, so the file it names decides the edge.
        solution.WriteText("src/A/Here.txt", string.Empty);
        WriteProject(string.Empty, "<ProjectReference Include=\"Here.csproj\" Condition=\"Exists ('Here.txt')\" />\n"
            + "<ProjectReference Include=\"Missing.csproj\" Condition=\"Exists ('Missing.txt')\" />");

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/Here.csproj"]);
    }

    private void WriteProject(string properties, string items)
    {
        string body = (properties.Length == 0 ? string.Empty : "<PropertyGroup>" + properties + "</PropertyGroup>\n")
            + "<ItemGroup>\n" + items + "\n</ItemGroup>";
        solution.WriteText(ProjectPath, SdkProject(body));
    }
}
