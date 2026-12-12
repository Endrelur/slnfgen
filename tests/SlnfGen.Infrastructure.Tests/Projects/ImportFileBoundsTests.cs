using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Infrastructure.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects;

/// <summary>
/// Checks the bounds on imported files: the 10 MB size limit, the 1,000 Import elements per file, the time a file with many
/// imports takes, and what a finding says about a file outside the solution. Each check runs on the evaluator (the default)
/// and on the walk of the 0.1.x reader.
/// </summary>
public sealed class ImportFileBoundsTests : IDisposable
{
    private const string SdkProject = "App/App.csproj";
    private const int ImportsPerFile = 1000;
    private const int ImportedFileLimitBytes = 10 * 1024 * 1024;
    private const int BoundSeconds = 10;

    private readonly TempDirectory solution = new();
    private readonly TempDirectory outside = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
        outside.Dispose();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_ImportedFileWithMoreImportElementsThanTheBound_WarnsOnceAndIgnoresTheRest(bool followImports)
    {
        IEnumerable<string> elements = Enumerable.Range(0, ImportsPerFile)
            .Select(_ => "  <Import Project=\"Never.targets\" Condition=\"false\" />");
        solution.WriteText("App/Directory.Build.targets", ProjectXml.PlainDocument([.. elements, ProjectXml.Import("Late.targets")]));
        solution.WriteText("App/Late.targets", ProjectXml.PlainDocument(ProjectXml.Reference("..\\Lib\\Lib.csproj")));
        WriteSdkProject();

        ProjectReferences references = ReadSdkProject(followImports);

        ImportFindings.Limits(references).Select(reference => reference.Reason)
            .ShouldBe(["has more than 1000 Import elements: the first 1000 are read and the rest are ignored"]);
        ImportFindings.Unfollowed(references).ShouldBeEmpty();
        references.Resolved.ShouldBeEmpty();
    }

    public static TheoryData<bool, bool, int, int> ConditionalImportCounts()
    {
        var data = new TheoryData<bool, bool, int, int>();
        foreach (bool followImports in new[] { false, true })
        {
            foreach (bool nested in new[] { false, true })
            {
                data.Add(followImports, nested, ImportsPerFile - 1, 0);
                data.Add(followImports, nested, ImportsPerFile, 0);
                data.Add(followImports, nested, ImportsPerFile + 1, 1);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ConditionalImportCounts))]
    public void Read_ConditionalImportElementsAroundTheBound_WarnOnlyAboveIt(bool followImports, bool nested, int importCount, int expectedWarnings)
    {
        // A conditional Import counts toward the bound like any other. Nested, the conditions are on the ImportGroup, and the
        // Import elements have none of their own, so the bound must hold for the elements inside a conditional group too.
        string element = nested ? "  <Import Project=\"Never.targets\" />" : "  <Import Project=\"Never.targets\" Condition=\"false\" />";
        IEnumerable<string> elements = Enumerable.Range(0, importCount).Select(_ => element);
        string content = nested
            ? ProjectXml.PlainDocument(["  <ImportGroup Condition=\"false\">", .. elements, "  </ImportGroup>"])
            : ProjectXml.PlainDocument([.. elements]);
        solution.WriteText("App/Directory.Build.targets", content);
        WriteSdkProject();

        ProjectReferences references = ReadSdkProject(followImports);

        // The reason is checked as well: a project-wide budget of 1000 visited Import elements gives a warning of the same kind
        // for the same file, so the kind alone would not tell a bound that failed to apply from the budget.
        if (expectedWarnings == 0)
        {
            ImportFindings.Limits(references).ShouldBeEmpty();
        }
        else
        {
            ImportFindings.Limits(references).Select(reference => reference.Reason).ShouldBe([ImportLimits.TooManyImportsReason]);
        }

        ImportFindings.Unfollowed(references).ShouldBeEmpty();
        references.Resolved.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_ImportedFileOverTenMegabytes_IsReportedAsUnreadable(bool followImports)
    {
        solution.WriteText("App/Directory.Build.targets", OversizedDocument());
        WriteSdkProject();

        ProjectReferences references = ReadSdkProject(followImports);

        ImportFindings.Unreadable(references).Select(reference => reference.Reason)
            .ShouldBe([$"Imported file 'App/Directory.Build.targets' is {ImportedFileLimitBytes + 1} bytes, which is larger than the limit of 10 MB ({ImportedFileLimitBytes} bytes)."]);
        references.Resolved.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_ImportedFileOutsideTheSolutionWithBadXml_NamesNoElementOfTheFile(bool followImports)
    {
        string outsideFile = outside.WriteText("Outside.targets", "<Project>\n  <SecretElement>\n  </OtherElement>\n</Project>\n");
        solution.WriteText("App/Directory.Build.targets", ProjectXml.PlainDocument(ProjectXml.Import(outsideFile)));
        WriteSdkProject();

        string reason = ImportFindings.Unreadable(ReadSdkProject(followImports)).Single().Reason;

        // The line and position would show that the file exists and can be read, so a file outside gets the generic phrase.
        reason.ShouldContain("could not be read");
        reason.ShouldNotContain("XML");
        reason.ShouldNotContain("SecretElement");
        reason.ShouldNotContain("OtherElement");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_ImportedFileOutsideTheSolutionOverTheLimit_ReportsNoSizeAndNoType(bool followImports)
    {
        string outsideFile = outside.WriteText("Outside.targets", OversizedDocument());
        solution.WriteText("App/Directory.Build.targets", ProjectXml.PlainDocument(ProjectXml.Import(outsideFile)));
        WriteSdkProject();

        string reason = ImportFindings.Unreadable(ReadSdkProject(followImports)).Single().Reason;

        reason.ShouldContain("could not be read");
        reason.ShouldNotContain((ImportedFileLimitBytes + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
        reason.ShouldNotContain("bytes");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_ImportedFileInsideTheSolutionWithBadXml_ShowsTheSolutionRelativePath(bool followImports)
    {
        solution.WriteText("App/Broken.targets", "<Project>\n  <Element>\n</Project>\n");
        solution.WriteText("App/Directory.Build.targets", ProjectXml.PlainDocument(ProjectXml.Import("Broken.targets")));
        WriteSdkProject();

        string reason = ImportFindings.Unreadable(ReadSdkProject(followImports)).Single().Reason;

        reason.ShouldContain("Imported file 'App/Broken.targets' is not valid XML");
        reason.ShouldNotContain(solution.FullPath);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_ImportedFileInsideTheSolutionWithBadXml_NamesNoElementAndGivesThePosition(bool followImports)
    {
        solution.WriteText("App/Broken.targets", "<Project>\n  <SecretElement>\n  </OtherElement>\n</Project>\n");
        solution.WriteText("App/Directory.Build.targets", ProjectXml.PlainDocument(ProjectXml.Import("Broken.targets")));
        WriteSdkProject();

        string reason = ImportFindings.Unreadable(ReadSdkProject(followImports)).Single().Reason;

        // Inside the solution the reason gives the line and position of the error, which say where the file is wrong, but not the
        // names of its elements, which the file may hold secrets in.
        reason.ShouldMatch(@"is not valid XML at line 3, position \d+\.$");
        reason.ShouldNotContain("SecretElement");
        reason.ShouldNotContain("OtherElement");
    }

    [Fact]
    public async Task Read_TenMegabyteFileWithManyImports_FinishesWithinTheBound()
    {
        solution.WriteText("App/Directory.Build.targets", OversizedDocument(ImportedFileLimitBytes - (64 * 1024), importLines: true));
        WriteSdkProject();

        ProjectReferences? references = null;

        bool finished = await WithinBound.FinishesAsync(() => references = ReadSdkProject(followImports: true), BoundSeconds);

        finished.ShouldBeTrue($"the read did not finish within {BoundSeconds} seconds");
        ImportFindings.Limits(references!).Any(reference => reference.Reason.Contains("1000 Import", StringComparison.Ordinal))
            .ShouldBeTrue("the file holds more than 1000 Import elements, so the rest must be ignored and reported");
    }

    /// <summary>
    /// A Directory.Build.targets document of one byte over the limit, or of the given size when importLines is set, which
    /// holds one Import element per line and so has many imports.
    /// </summary>
    /// <param name="size">The size of the document in bytes, when the lines are used.</param>
    /// <param name="importLines">True to fill the document with Import elements of an existing file.</param>
    /// <returns>The document text.</returns>
    private static string OversizedDocument(int size = ImportedFileLimitBytes + 1, bool importLines = false)
    {
        const string head = "<Project>\n";
        const string tail = "</Project>\n";
        if (importLines)
        {
            var builder = new System.Text.StringBuilder(size + 64);
            builder.Append(head);
            while (builder.Length < size - tail.Length)
            {
                builder.Append("  <Import Project=\"Shared.targets\" />\n");
            }

            return builder.Append(tail).ToString();
        }

        string padding = new('x', Math.Max(0, size - head.Length - tail.Length - "<!--  -->\n".Length));
        return head + "<!-- " + padding + " -->\n" + tail;
    }

    private void WriteSdkProject()
    {
        solution.WriteText(SdkProject, ProjectXml.Document());
    }

    private ProjectReferences ReadSdkProject(bool followImports)
    {
        return ResultAssertions.ValueOf(ProjectReads.Read(solution, SdkProject, followImports: followImports));
    }
}
