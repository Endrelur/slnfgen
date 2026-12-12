using Shouldly;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Infrastructure.Solutions;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Solutions;

/// <summary>
/// Checks that a solution entry whose path is a web address (http or https) is not a project and is kept as a web site, in
/// both solution formats, and that a relative path with a colon in a folder name is still a project.
/// </summary>
public sealed class WebSiteEntryTests : IDisposable
{
    private const string ProjectTypeId = "{9A19103F-16F7-4668-BE54-9A1E7A4F7556}";
    private const string WebSiteTypeId = "{E24C65DC-7377-472B-9ABA-BC803B73C61A}";
    private const string WebSiteAddress = "http://localhost:3961";

    private readonly TempDirectory directory = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public void ReadSln_WebSiteEntry_IsNotAProjectAndIsKeptWithItsNameAndAddress()
    {
        string solutionPath = directory.WriteText("App.sln", SlnWith(
            ProjectLine(ProjectTypeId, "App", "src\\App\\App.csproj"),
            ProjectLine(WebSiteTypeId, "Umbraco.Web.UI.Client", WebSiteAddress)));

        SolutionModel model = ResultAssertions.ValueOf(new SolutionReader().Read(solutionPath));

        ProjectTextsOf(model).ShouldBe(["src/App/App.csproj"]);
        model.WebSites.ShouldBe([new SolutionWebSite(Name: "Umbraco.Web.UI.Client", Address: WebSiteAddress)]);
    }

    [Fact]
    public void ReadSln_HttpsEntry_IsAWebSite()
    {
        string solutionPath = directory.WriteText("App.sln", SlnWith(
            ProjectLine(WebSiteTypeId, "Secure", "https://example.test/site")));

        SolutionModel model = ResultAssertions.ValueOf(new SolutionReader().Read(solutionPath));

        ProjectTextsOf(model).ShouldBeEmpty();
        model.WebSites.ShouldBe([new SolutionWebSite(Name: "Secure", Address: "https://example.test/site")]);
    }

    [Fact]
    public void ReadSln_RelativePathWithColonInFolderName_IsAProject()
    {
        string solutionPath = directory.WriteText("App.sln", SlnWith(
            ProjectLine(ProjectTypeId, "Colon", "src\\http:x\\Colon.csproj")));

        SolutionModel model = ResultAssertions.ValueOf(new SolutionReader().Read(solutionPath));

        ProjectTextsOf(model).ShouldBe(["src/http:x/Colon.csproj"]);
        model.WebSites.ShouldBeEmpty();
    }

    [Fact]
    public void ReadSlnx_WebSiteEntry_IsNotAProjectAndIsKeptWithItsAddress()
    {
        string solutionPath = directory.WriteText("App.slnx", SlnxWith(
            "  <Project Path=\"src/App/App.csproj\" />",
            $"  <Project Path=\"{WebSiteAddress}\" />"));

        SolutionModel model = ResultAssertions.ValueOf(new SolutionReader().Read(solutionPath));

        ProjectTextsOf(model).ShouldBe(["src/App/App.csproj"]);
        model.WebSites.ShouldBe([new SolutionWebSite(Name: null, Address: WebSiteAddress)]);
    }

    [Fact]
    public void ReadSlnx_HttpEntryThatUriRejects_IsStillAWebSite()
    {
        // an address with an unescaped @ in its password, or a host longer than the URI parser takes, failed Uri parsing and fell
        // through to a project path, so GEN003 printed the credentials and the run exited 4. Any http:// or https:// entry is a site.
        string longHost = "http://" + new string('h', 4000) + "/";
        string solutionPath = directory.WriteText("App.slnx", SlnxWith(
            "  <Project Path=\"src/App/App.csproj\" />",
            "  <Project Path=\"http://u:p@ss@host/\" />",
            $"  <Project Path=\"{longHost}\" />",
            "  <Project Path=\"HTTPS://x/\" />"));

        SolutionModel model = ResultAssertions.ValueOf(new SolutionReader().Read(solutionPath));

        ProjectTextsOf(model).ShouldBe(["src/App/App.csproj"]);
        model.WebSites.Count.ShouldBe(3);
    }

    [Theory]
    [InlineData(" http://u:PWSECRET@h/")]
    [InlineData("ftp://u:PWSECRET@h/p")]
    [InlineData("file://u:PWSECRET@h/x")]
    [InlineData("gopher://u:PWSECRET@h")]
    [InlineData("http:PWSECRET@host")]
    public void ReadSlnx_AddressEntry_IsAWebSiteAndNotAProject(string address)
    {
        // An address of any scheme, or one with a leading space, is never read as a project path, so GEN003 never prints it.
        string solutionPath = directory.WriteText("App.slnx", SlnxWith($"  <Project Path=\"{address}\" />"));

        SolutionModel model = ResultAssertions.ValueOf(new SolutionReader().Read(solutionPath));

        ProjectTextsOf(model).ShouldBeEmpty();
        model.WebSites.Count.ShouldBe(1);
    }

    private static List<string> ProjectTextsOf(SolutionModel model)
    {
        return model.Projects.Select(project => project.Value).ToList();
    }

    private static string ProjectLine(string typeId, string name, string path)
    {
        string guid = Guid.NewGuid().ToString("B").ToUpperInvariant();
        return $"Project(\"{typeId}\") = \"{name}\", \"{path}\", \"{guid}\"\nEndProject";
    }

    private static string SlnWith(params string[] projectBlocks)
    {
        return "Microsoft Visual Studio Solution File, Format Version 12.00\n"
            + string.Join("\n", projectBlocks) + "\n"
            + "Global\nEndGlobal\n";
    }

    private static string SlnxWith(params string[] projectLines)
    {
        return "<Solution>\n" + string.Join("\n", projectLines) + "\n</Solution>\n";
    }
}
