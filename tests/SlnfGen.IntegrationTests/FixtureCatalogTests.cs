using Shouldly;
using SlnfGen.IntegrationTests.Support;
using Xunit;

namespace SlnfGen.IntegrationTests;

/// <summary>
/// Reads fixtures.json without any checkout: the thirty corpus entries parse, the three integration fixtures keep their
/// expectations, and the entries that only the statistics corpus uses need neither expectations nor a central project.
/// </summary>
public sealed class FixtureCatalogTests
{
    private static readonly string[] IntegrationNames = ["sdk", "roslyn", "aspnetcore"];

    private static readonly string[] CorpusOnlyNames =
    [
        "jellyfin", "skiasharp", "aspire", "orleans", "extensions", "arcade", "reactive", "orchardcore", "powershell",
        "avalonia", "nunit", "dapper", "umbraco", "machinelearning", "winforms", "semantic-kernel", "azure-functions-host",
        "efcore", "fsharp", "nuget-client", "msbuild", "bitwarden-server", "osu", "newtonsoft-json", "xunit",
    ];

    [Fact]
    public void AllThirtyEntriesParse()
    {
        IReadOnlyDictionary<string, FixturePin> pins = FixtureCatalog.ReadAll();

        pins.Count.ShouldBe(30);
        pins.Keys.ShouldBe(IntegrationNames.Concat(["iot", "garnet"]).Concat(CorpusOnlyNames), ignoreOrder: true);
    }

    [Fact]
    public void EveryEntryHasAUrlACommitASolutionAndPurposes()
    {
        foreach (KeyValuePair<string, FixturePin> entry in FixtureCatalog.ReadAll())
        {
            entry.Value.Url.ShouldStartWith("https://github.com/", customMessage: entry.Key);
            entry.Value.Commit.Length.ShouldBe(40, customMessage: entry.Key);
            entry.Value.Solution.ShouldNotBeNullOrWhiteSpace(customMessage: entry.Key);
            entry.Value.PurposeList().ShouldNotBeEmpty(customMessage: entry.Key);
        }
    }

    [Fact]
    public void TheThreeIntegrationFixturesKeepTheirExpectations()
    {
        IReadOnlyDictionary<string, FixturePin> pins = FixtureCatalog.ReadAll();

        foreach (string name in IntegrationNames)
        {
            pins[name].PurposeList().Any(purpose => string.Equals(purpose, "integration", StringComparison.Ordinal)).ShouldBeTrue(customMessage: name);
            pins[name].Expectations.ShouldNotBeNull(customMessage: name);
            pins[name].CentralProject.ShouldNotBeNullOrWhiteSpace(customMessage: name);
        }
    }

    [Fact]
    public void TheCorpusOnlyEntriesNeedNeitherExpectationsNorACentralProject()
    {
        IReadOnlyDictionary<string, FixturePin> pins = FixtureCatalog.ReadAll();

        foreach (string name in CorpusOnlyNames)
        {
            pins[name].PurposeList().ShouldBe(["corpus"], customMessage: name);
            pins[name].Expectations.ShouldBeNull(customMessage: name);
            pins[name].CentralProject.ShouldBeNull(customMessage: name);
        }
    }

    [Fact]
    public void OnlyTheIntegrationEntriesHaveTheIntegrationPurpose()
    {
        IReadOnlyDictionary<string, FixturePin> pins = FixtureCatalog.ReadAll();

        pins.Where(entry => entry.Value.PurposeList().Any(purpose => string.Equals(purpose, "integration", StringComparison.Ordinal)))
            .Select(entry => entry.Key)
            .Order(StringComparer.Ordinal).ToArray()
            .ShouldBe(IntegrationNames.Order(StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void RequireExpectationsNamesTheMissingFieldWhenAnEntryHasNone()
    {
        FixturePin pin = FixtureCatalog.ReadAll()["xunit"];

        Should.Throw<InvalidOperationException>(() => pin.RequireExpectations()).Message.ShouldContain("xunit");
    }
}
