using Shouldly;
using SlnfGen.Application.Solutions;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Solutions;

public sealed class SolutionGraphFindingsTests
{
    private const string SolutionPath = "/repo/src/App.slnx";
    private const string AppPath = "App/App.csproj";
    private const string LibPath = "Lib/Lib.csproj";
    private const string BrokenPath = "Broken/Broken.csproj";

    private readonly GenerateTestBench bench = new();

    [Fact]
    public void Load_ReferenceOutsideSolution_ReportsWarningNamingSourceAndTarget()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath).WithProject(AppPath, "../Shared/Shared.csproj"));

        Load().Findings.ShouldBeFinding("GEN001", Severity.Warning, AppPath, "../Shared/Shared.csproj");
    }

    [Fact]
    public void Load_UnresolvedReference_ReportsWarningWithFileIncludeAndReason()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath).WithUnresolvedReference(
            path: AppPath,
            include: "$(Missing)/Lib.csproj",
            reason: "Property Missing is not defined.",
            kind: UnresolvedReferenceKind.UndefinedProperty));

        Load().Findings.ShouldBeFinding(
            "GEN002",
            Severity.Warning,
            AppPath,
            "$(Missing)/Lib.csproj",
            "Property Missing is not defined.");
    }

    [Fact]
    public void Load_UnreadableProject_ReportsErrorNamingProjectAndReason()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath).WithUnreadableProject(BrokenPath, "Malformed XML."));

        Load().Findings.ShouldBeFinding("GEN003", Severity.Error, BrokenPath, "Malformed XML.");
    }

    [Fact]
    public void Load_UnreadableProject_StillLoadsOtherProjectsAndTheirEdges()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath)
            .WithUnreadableProject(BrokenPath, "Malformed XML.")
            .WithProject(AppPath, BrokenPath)
            .WithProject(LibPath, AppPath));

        ProjectGraph graph = GraphQueries.GraphOf(Load(), SolutionPath);

        graph.DependenciesOf(GraphQueries.IdOf(graph, AppPath)).ToArray()
            .ShouldBe([GraphQueries.IdOf(graph, BrokenPath)]);
        graph.DependenciesOf(GraphQueries.IdOf(graph, LibPath)).ToArray()
            .ShouldBe([GraphQueries.IdOf(graph, AppPath)]);
        graph.DependenciesOf(GraphQueries.IdOf(graph, BrokenPath)).ToArray().ShouldBeEmpty();
    }

    [Fact]
    public void Load_WebSiteEntry_ReportsInformationGen008NamingTheEntryAndItsAddress()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath)
            .WithProject(AppPath)
            .WithWebSite(name: "Umbraco.Web.UI.Client", address: "http://localhost:3961"));

        Load().Findings.ShouldBeFinding(
            "GEN008",
            Severity.Info,
            "Umbraco.Web.UI.Client",
            "http://localhost:3961");
    }

    [Fact]
    public void Load_WebSiteEntryWithoutName_ReportsGen008NamingTheAddress()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath)
            .WithProject(AppPath)
            .WithWebSite(name: null, address: "http://localhost:3961"));

        Load().Findings.ShouldBeFinding("GEN008", Severity.Info, "http://localhost:3961");
    }

    [Theory]
    [InlineData("http://admin:hunter2@host:8080/app?token=QUERYSECRET#fragsecret", "http://host:8080/app")]
    [InlineData("https://ghp_tokensecret@github.com/x/", "https://github.com/x/")]
    [InlineData("http://u:p@ss@host/", "http://host/")]
    [InlineData("HTTP://host?token=QUERYSECRET", "HTTP://host")]
    public void Load_WebSiteEntryWithCredentialsOrQuery_PrintsSchemeHostAndPathOnly(string address, string shown)
    {
        // Security review F11: the user info, the query and the fragment of a web site address are never printed.
        bench.Solutions.Add(new SolutionFixture(SolutionPath)
            .WithProject(AppPath)
            .WithWebSite(name: null, address: address));

        Finding finding = Load().Findings.Single(item => string.Equals(item.Id, "GEN008", StringComparison.Ordinal));

        finding.Message.ShouldContain($"'{shown}'");
        foreach (string secret in new[] { "admin", "hunter2", "QUERYSECRET", "fragsecret", "tokensecret", "p@ss", "u:" })
        {
            finding.Message.ShouldNotContain(secret);
        }
    }

    [Fact]
    public void Load_WebSiteEntryWithAVeryLongAddress_IsShortened()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath)
            .WithProject(AppPath)
            .WithWebSite(name: null, address: "http://" + new string('h', 200_000) + "/"));

        Load().Findings.Single(item => string.Equals(item.Id, "GEN008", StringComparison.Ordinal)).Message.Length.ShouldBeLessThan(400);
    }

    private SolutionGraphSet Load()
    {
        return ResultAssertions.ValueOf(SolutionGraphLoading.Load(bench, 1, CancellationToken.None, SolutionPath));
    }
}
