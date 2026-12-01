using Shouldly;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Checks that path assertions accept both separator spellings of one location, using the strings that Windows CI produced.
/// These tests run on every platform, so a backslash result is checked on Linux too.
/// </summary>
public sealed class PathAssertionsTests
{
    [Fact]
    public void ShouldBeSamePathAs_WindowsResultAgainstForwardSlashExpectation_Passes()
    {
        string windowsResult = @"C:\Users\runner\AppData\Local\Temp\slnfgen-tests\0123\filters\backend.slnf";
        string forwardSlashExpectation = @"C:\Users\runner\AppData\Local\Temp\slnfgen-tests\0123/filters/backend.slnf";

        windowsResult.ShouldBeSamePathAs(forwardSlashExpectation);
    }

    [Fact]
    public void ShouldBeSamePathAs_ProjectPathResultAgainstWindowsExpectation_Passes()
    {
        string projectPathResult = "C:/Users/runner/AppData/Local/Temp/slnfgen-tests/0123/App/Missing.csproj";
        string windowsExpectation = @"C:\Users\runner\AppData\Local\Temp\slnfgen-tests\0123\App/Missing.csproj";

        projectPathResult.ShouldBeSamePathAs(windowsExpectation);
    }

    [Fact]
    public void ShouldBeSamePathAs_DifferentFileName_Fails()
    {
        Should.Throw<ShouldAssertException>(() => @"C:\work\a\backend.slnf".ShouldBeSamePathAs("C:/work/a/frontend.slnf"));
    }

    [Fact]
    public void ShouldBeSamePathsAs_WindowsListAgainstForwardSlashList_Passes()
    {
        string[] windowsListing = [@"C:\work\filters\backend.slnf"];

        windowsListing.ShouldBeSamePathsAs(["C:/work/filters/backend.slnf"]);
    }

    [Fact]
    public void ShouldBeSamePathsAs_ListWithAnExtraEntry_Fails()
    {
        string[] listing = [@"C:\work\filters\backend.slnf", @"C:\work\filters\extra.slnf"];

        Should.Throw<ShouldAssertException>(() => listing.ShouldBeSamePathsAs(["C:/work/filters/backend.slnf"]));
    }
}
