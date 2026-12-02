using Shouldly;
using SlnfGen.Domain.Projects;
using Xunit;

namespace SlnfGen.Domain.Tests.Projects;

public sealed class ProjectPathTests
{
    [Fact]
    public void From_BackslashSeparators_BecomeForwardSlashes()
    {
        var path = ProjectPath.From(@"src\App\App.csproj");

        path.Value.ShouldBe("src/App/App.csproj");
    }

    [Fact]
    public void From_LeadingDotSlash_IsRemoved()
    {
        var path = ProjectPath.From("./src/App.csproj");

        path.Value.ShouldBe("src/App.csproj");
    }

    [Fact]
    public void From_InnerDotSegment_IsRemoved()
    {
        var path = ProjectPath.From("src/./App.csproj");

        path.Value.ShouldBe("src/App.csproj");
    }

    [Fact]
    public void From_ParentSegmentInTheMiddle_IsResolved()
    {
        var path = ProjectPath.From("/repo/src/devices/../System.Device.Gpio/App.csproj");

        path.Value.ShouldBe("/repo/src/System.Device.Gpio/App.csproj");
    }

    [Fact]
    public void From_ParentSegmentInARelativePath_IsResolved()
    {
        var path = ProjectPath.From("src/devices/../System.Device.Gpio/App.csproj");

        path.Value.ShouldBe("src/System.Device.Gpio/App.csproj");
    }

    [Fact]
    public void From_DuplicateSeparators_Collapse()
    {
        var path = ProjectPath.From("src//App///App.csproj");

        path.Value.ShouldBe("src/App/App.csproj");
    }

    [Fact]
    public void From_TrailingSeparator_IsTrimmed()
    {
        var path = ProjectPath.From(@"src\App\");

        path.Value.ShouldBe("src/App");
    }

    [Fact]
    public void From_RootedPath_KeepsLeadingSeparator()
    {
        var path = ProjectPath.From("/home/dev/App.csproj");

        path.Value.ShouldBe("/home/dev/App.csproj");
    }

    [Fact]
    public void From_ParentSegments_AreKeptForCombineToResolve()
    {
        var path = ProjectPath.From("../Lib/Lib.csproj");

        path.Value.ShouldBe("../Lib/Lib.csproj");
    }

    [Fact]
    public void From_EmptyString_IsEmptyPath()
    {
        var path = ProjectPath.From(string.Empty);

        path.Value.ShouldBeEmpty();
    }

    [Fact]
    public void Equality_DifferentCaseSamePath_IsEqual()
    {
        var upper = ProjectPath.From("Src/App.csproj");
        var lower = ProjectPath.From("src/app.csproj");

        (upper == lower).ShouldBeTrue();
        upper.Equals(lower).ShouldBeTrue();
    }

    [Fact]
    public void Equality_BackslashAndSlash_AreEqual()
    {
        var backslash = ProjectPath.From(@"src\App.csproj");
        var slash = ProjectPath.From("src/App.csproj");

        backslash.ShouldBe(slash);
    }

    [Fact]
    public void Equality_DifferentFileNames_AreNotEqual()
    {
        var first = ProjectPath.From("src/App.csproj");
        var second = ProjectPath.From("src/Lib.csproj");

        (first != second).ShouldBeTrue();
    }

    [Fact]
    public void HashCode_DifferentCaseSamePath_IsEqual()
    {
        var upper = ProjectPath.From("SRC/App.csproj");
        var lower = ProjectPath.From("src/app.csproj");

        upper.GetHashCode().ShouldBe(lower.GetHashCode());
    }

    [Fact]
    public void Dictionary_LookupIgnoresCase()
    {
        Dictionary<ProjectPath, int> ids = new()
        {
            [ProjectPath.From("src/App.csproj")] = 7,
        };

        ids.TryGetValue(ProjectPath.From("SRC/APP.CSPROJ"), out int id).ShouldBeTrue();
        id.ShouldBe(7);
    }

    [Fact]
    public void FileName_ReturnsLastSegment()
    {
        var path = ProjectPath.From("src/App/App.Tests.csproj");

        path.FileName.ShouldBe("App.Tests.csproj");
    }

    [Fact]
    public void NameWithoutExtension_RemovesOnlyTheLastExtension()
    {
        var path = ProjectPath.From("src/App/App.Tests.csproj");

        path.NameWithoutExtension.ShouldBe("App.Tests");
    }

    [Fact]
    public void NameWithoutExtension_WithoutExtension_ReturnsFileName()
    {
        var path = ProjectPath.From("build/Makefile");

        path.NameWithoutExtension.ShouldBe("Makefile");
    }

    [Fact]
    public void Directory_ReturnsParentPath()
    {
        var path = ProjectPath.From("src/App/App.csproj");

        path.Directory.Value.ShouldBe("src/App");
    }

    [Fact]
    public void Directory_FileAtRoot_IsEmptyPath()
    {
        var path = ProjectPath.From("App.csproj");

        path.Directory.Value.ShouldBeEmpty();
    }

    [Fact]
    public void Directory_FileDirectlyUnderRootSeparator_IsRootSeparator()
    {
        var path = ProjectPath.From("/App.csproj");

        path.Directory.Value.ShouldBe("/");
    }

    [Fact]
    public void Combine_ChildPath_AppendsToDirectory()
    {
        var directory = ProjectPath.From("src/App");

        ProjectPath combined = directory.Combine("Lib/Lib.csproj");

        combined.Value.ShouldBe("src/App/Lib/Lib.csproj");
    }

    [Fact]
    public void Combine_ParentSegment_ResolvesAgainstDirectory()
    {
        var directory = ProjectPath.From("src/App");

        ProjectPath combined = directory.Combine("../Lib/Lib.csproj");

        combined.Value.ShouldBe("src/Lib/Lib.csproj");
    }

    [Fact]
    public void Combine_SeveralParentSegments_ResolveEachLevel()
    {
        var directory = ProjectPath.From("src/App/Deep");

        ProjectPath combined = directory.Combine("../../Shared/Shared.csproj");

        combined.Value.ShouldBe("src/Shared/Shared.csproj");
    }

    [Fact]
    public void Combine_ParentSegmentsAboveStart_KeepThem()
    {
        var directory = ProjectPath.From("src");

        ProjectPath combined = directory.Combine("../../x.csproj");

        combined.Value.ShouldBe("../x.csproj");
    }

    [Fact]
    public void Combine_FromEmptyDirectory_ReturnsRelativePath()
    {
        var directory = ProjectPath.From(string.Empty);

        ProjectPath combined = directory.Combine("Lib/Lib.csproj");

        combined.Value.ShouldBe("Lib/Lib.csproj");
    }

    [Fact]
    public void Combine_FromEmptyDirectoryWithParentSegment_KeepsParentSegment()
    {
        var directory = ProjectPath.From(string.Empty);

        ProjectPath combined = directory.Combine("../Lib/Lib.csproj");

        combined.Value.ShouldBe("../Lib/Lib.csproj");
    }

    [Fact]
    public void Combine_BackslashRelative_IsNormalised()
    {
        var directory = ProjectPath.From("src/App");

        ProjectPath combined = directory.Combine(@"..\Lib\Lib.csproj");

        combined.Value.ShouldBe("src/Lib/Lib.csproj");
    }

    [Fact]
    public void Combine_DotSegment_IsIgnored()
    {
        var directory = ProjectPath.From("src");

        ProjectPath combined = directory.Combine("./Lib/x.csproj");

        combined.Value.ShouldBe("src/Lib/x.csproj");
    }

    [Fact]
    public void Combine_RootedRelative_ReturnsRelativeAsIs()
    {
        var directory = ProjectPath.From("src");

        ProjectPath combined = directory.Combine("/abs/Lib.csproj");

        combined.Value.ShouldBe("/abs/Lib.csproj");
    }

    [Fact]
    public void Combine_RootedDirectoryWithParentSegment_StaysAtRoot()
    {
        var directory = ProjectPath.From("/src");

        ProjectPath combined = directory.Combine("../../x.csproj");

        combined.Value.ShouldBe("/x.csproj");
    }

    [Fact]
    public void Relative_FileInsideDirectory_IsFileName()
    {
        var directory = ProjectPath.From("src/App");
        var file = ProjectPath.From("src/App/App.csproj");

        var relative = ProjectPath.Relative(fromDirectory: directory, toPath: file);

        relative.Value.ShouldBe("App.csproj");
    }

    [Fact]
    public void Relative_SiblingDirectory_GoesUpThenDown()
    {
        var directory = ProjectPath.From("src/App");
        var file = ProjectPath.From("src/Lib/Lib.csproj");

        var relative = ProjectPath.Relative(fromDirectory: directory, toPath: file);

        relative.Value.ShouldBe("../Lib/Lib.csproj");
    }

    [Fact]
    public void Relative_DifferentCaseInDirectory_MatchesSegments()
    {
        var directory = ProjectPath.From("SRC/app");
        var file = ProjectPath.From("src/App/x.csproj");

        var relative = ProjectPath.Relative(fromDirectory: directory, toPath: file);

        relative.Value.ShouldBe("x.csproj");
    }

    [Fact]
    public void Relative_FromRootToNestedFile_IsFullPath()
    {
        var directory = ProjectPath.From(string.Empty);
        var file = ProjectPath.From("src/App.csproj");

        var relative = ProjectPath.Relative(fromDirectory: directory, toPath: file);

        relative.Value.ShouldBe("src/App.csproj");
    }

    [Fact]
    public void Relative_DirectoryUpwards_GoesUpForEachLevel()
    {
        var directory = ProjectPath.From("src/App/Deep");
        var target = ProjectPath.From("src/App");

        var relative = ProjectPath.Relative(fromDirectory: directory, toPath: target);

        relative.Value.ShouldBe("..");
    }

    [Fact]
    public void Relative_CombinedWithFrom_RoundTripsToTheSameFile()
    {
        var directory = ProjectPath.From("src/App");
        var file = ProjectPath.From("src/Lib/Lib.csproj");

        var relative = ProjectPath.Relative(fromDirectory: directory, toPath: file);

        directory.Combine(relative.Value).ShouldBe(file);
    }

    [Fact]
    public void DefaultValue_ValueAndToStringAreEmpty()
    {
        ProjectPath path = default;

        path.Value.ShouldBeEmpty();
        path.ToString().ShouldBeEmpty();
    }

    [Fact]
    public void DefaultValue_EqualsEmptyFromPath()
    {
        ProjectPath path = default;

        path.ShouldBe(ProjectPath.From(string.Empty));
    }

    [Fact]
    public void DefaultValue_GetHashCodeMatchesEmptyPathWithoutThrowing()
    {
        ProjectPath path = default;

        path.GetHashCode().ShouldBe(ProjectPath.From(string.Empty).GetHashCode());
    }

    [Fact]
    public void DefaultValue_InDictionary_CanBeLookedUp()
    {
        Dictionary<ProjectPath, int> ids = new()
        {
            [ProjectPath.From(string.Empty)] = 1,
        };

        ids.TryGetValue(default, out int id).ShouldBeTrue();
        id.ShouldBe(1);
    }

    [Fact]
    public void DefaultValue_NamePropertiesAreEmpty()
    {
        ProjectPath path = default;

        path.FileName.ShouldBeEmpty();
        path.NameWithoutExtension.ShouldBeEmpty();
        path.Directory.Value.ShouldBeEmpty();
    }

    [Fact]
    public void DefaultValue_CombineTreatsItAsEmptyDirectory()
    {
        ProjectPath path = default;

        path.Combine("Lib/Lib.csproj").Value.ShouldBe("Lib/Lib.csproj");
    }

    [Fact]
    public void DefaultValue_AsRelativeSource_ExpressesTargetFromRoot()
    {
        var target = ProjectPath.From("src/App.csproj");

        var relative = ProjectPath.Relative(fromDirectory: default, toPath: target);

        relative.Value.ShouldBe("src/App.csproj");
    }

    [Theory]
    [InlineData("/repo/src/App/App.csproj")]
    [InlineData("src/App/App.csproj")]
    [InlineData("C:/repo/App.csproj")]
    public void From_TextThatIsAlreadyNormalised_KeepsTheSameText(string text)
    {
        // A path read from a normalised source costs no new text; the reader resolves thousands of such paths per run.
        ReferenceEquals(ProjectPath.From(text).Value, text).ShouldBeTrue();
    }

    [Theory]
    [InlineData("/repo//src", "/repo/src")]
    [InlineData("/repo/./src", "/repo/src")]
    [InlineData("/repo/x/../src", "/repo/src")]
    [InlineData("/repo/src/", "/repo/src")]
    [InlineData("\\repo\\src", "/repo/src")]
    [InlineData("../src", "../src")]
    [InlineData("/", "/")]
    public void From_TextThatIsNotNormalised_IsResolved(string text, string expected)
    {
        ProjectPath.From(text).Value.ShouldBe(expected);
    }

    [Theory]
    [InlineData("/x", true)]
    [InlineData("\\x", true)]
    [InlineData("C:", true)]
    [InlineData("C:lib", true)]
    [InlineData("c:\\x", true)]
    [InlineData("1:x", false)]
    [InlineData(":x", false)]
    [InlineData("lib", false)]
    [InlineData("", false)]
    public void IsRooted_OneRuleForEveryReader_NeedsASeparatorOrAnAsciiDriveLetter(string text, bool expected)
    {
        ProjectPath.IsRooted(text).ShouldBe(expected);
    }
}
