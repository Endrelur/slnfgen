using Shouldly;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Solutions;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Solutions.SlnxAgreementSamples;

namespace SlnfGen.Infrastructure.Tests.Solutions;

/// <summary>
/// Compares slnfgen's <c>.slnx</c> reader with the Microsoft library on generated solutions. Where both read a file, the
/// project paths must match in the same order. Where the library refuses a file, slnfgen must refuse it too, with an input
/// error.
/// </summary>
public sealed class SlnxLibraryAgreementTests : IDisposable
{
    private readonly TempDirectory directory = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        directory.Dispose();
    }

    public static TheoryData<string, string> SolutionsBothReaders()
    {
        return new TheoryData<string, string>
        {
            { "projects at the root", ProjectsAtTheRoot },
            { "backslash paths", BackslashPaths },
            { "forward slash paths", ForwardSlashPaths },
            { "parent segments", ParentSegments },
            { "folder names five levels deep", FolderNamesFiveLevelsDeep },
            { "folders nested in folders", FoldersNestedInFolders },
            { "unicode names", UnicodeNames },
            { "project with children and a type", ProjectWithChildren },
            { "project inside a project", ProjectInsideProject },
            { "projects under configurations, and files", ProjectsUnderConfigurationsAndFiles },
            { "empty solution", EmptySolution },
            { "same name in the root and in a folder", SameNameInRootAndInFolder },
        };
    }

    public static TheoryData<string, string> SolutionsBothRefuse()
    {
        return new TheoryData<string, string>
        {
            { "same path twice", SamePathTwice },
            { "same path with other separators and case", SamePathOtherSeparatorsAndCase },
            { "same path through a parent segment", SamePathThroughParentSegment },
            { "project without a path", ProjectWithoutPath },
            { "project with an empty path", ProjectWithEmptyPath },
            { "project with a lower case path attribute", LowerCasePathAttribute },
            { "root element that is not a solution", RootElementIsNotSolution },
            { "empty file", EmptyFile },
            { "same name, other extension, in the root", SameNameDifferentExtensionInRoot },
            { "same name, other case, in a folder", SameNameDifferentCaseInFolder },
            { "same name through a parent segment", SameNameThroughParentSegment },
            { "same folder name twice", SameFolderNameTwice },
            { "folder name without a trailing slash", FolderNameWithoutTrailingSlash },
            { "folder name without a leading slash", FolderNameWithoutLeadingSlash },
            { "folder name of one slash", FolderNameIsOneSlash },
            { "folder name with a double slash", FolderNameWithDoubleSlash },
        };
    }

    // The library reports projects in its own tree order and writes separators as it likes, so the two lists are compared
    // after the rule that both readers share has normalised them. The order of the raw reader is tested separately.
    [Theory]
    [MemberData(nameof(SolutionsBothReaders))]
    public void Read_ListsTheSameProjectsInTheSameOrderAsTheLibrary(string sample, string solutionText)
    {
        string solutionPath = directory.WriteText("App.slnx", solutionText);

        var entries = SolutionLibraryOracle.ProjectPaths(solutionPath)
            .Select(path => new SolutionEntry(Path: path, Name: null))
            .ToList();
        List<ProjectPath> expected = SolutionProjectList.From(entries, Path.GetDirectoryName(solutionPath)!);
        SolutionModel model = ResultAssertions.ValueOf(new SolutionReader().Read(solutionPath));

        model.Projects.Select(project => project.Value).ShouldBe(
            expected.Select(project => project.Value).ToList(),
            customMessage: sample);
    }

    [Theory]
    [MemberData(nameof(SolutionsBothRefuse))]
    public void Read_RefusesWhatTheLibraryRefuses_WithAnInputError(string sample, string solutionText)
    {
        string solutionPath = directory.WriteText("App.slnx", solutionText);

        Assert.ThrowsAny<Exception>(() => SolutionLibraryOracle.ProjectPaths(solutionPath));
        Error error = ResultAssertions.ErrorOf(SlnxProjectReader.ReadFile(solutionPath));

        error.Code.ShouldBe(ErrorCode.SolutionUnreadable, customMessage: sample);
    }
}
