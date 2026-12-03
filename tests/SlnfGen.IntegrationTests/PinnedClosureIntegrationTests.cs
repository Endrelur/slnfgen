using Shouldly;
using SlnfGen.IntegrationTests.Accuracy;
using SlnfGen.IntegrationTests.Support;
using Xunit;

namespace SlnfGen.IntegrationTests;

/// <summary>
/// Checks the five pinned repositories (sdk, roslyn, aspnetcore, garnet and iot) against the reference closure of the union oracle
/// (spec scenarios 70). Every project of each solution is a start. The current build writes one filter per start, with
/// its dependencies. Against the 0.2.0 closures committed under Golden/closures-0.2.0, no start loses a member that the reference
/// closure has, and every member that a start gains is in the reference closure of that start or is explained by a GEN010 edge (an edge that
/// exists only under some operating systems): its project is in the start's closure, and the member is the edge's target or is in its closure.
/// </summary>
[Trait("Category", "Integration")]
[Trait("Repo", "pinned")]
public sealed class PinnedClosureIntegrationTests(ITestOutputHelper output)
{
    private const string UnionSpec = "Configuration=Debug,Release";
    private const string RepoRootValue = ".";
    private const int ReportedExamples = 20;
    private static readonly string[] OracleExtensions = [".csproj", ".vbproj", ".fsproj", ".vcxproj", ".proj"];

    /// <summary>
    /// The in-scope starts that the oracle cannot give a closure for, by fixture. The check names them so that a start that
    /// newly fails is an error, and never a silent pass.
    /// </summary>
    private static readonly Dictionary<string, string[]> KnownUnevaluated = new(StringComparer.Ordinal)
    {
        // The C++ projects of the Windows toolchain: MSBuild on Linux does not evaluate .vcxproj files, so the oracle gives no closure.
        ["aspnetcore"] =
        [
            "src/Installers/Windows/AspNetCoreModule-Setup/CustomAction/aspnetcoreCA.vcxproj",
            "src/Installers/Windows/AspNetCoreModule-Setup/IIS-Setup/IIS-Common/lib/IISSetup.CommonLib.vcxproj",
            "src/Installers/Windows/AspNetCoreModule-Setup/IIS-Setup/iisca/lib/iisca.vcxproj",
            "src/Servers/IIS/AspNetCoreModuleV2/AspNetCore/AspNetCore.vcxproj",
            "src/Servers/IIS/AspNetCoreModuleV2/CommonLib/CommonLib.vcxproj",
            "src/Servers/IIS/AspNetCoreModuleV2/CommonLibTests/CommonLibTests.vcxproj",
            "src/Servers/IIS/AspNetCoreModuleV2/IISLib/IISLib.vcxproj",
            "src/Servers/IIS/AspNetCoreModuleV2/InProcessRequestHandler/InProcessRequestHandler.vcxproj",
            "src/Servers/IIS/AspNetCoreModuleV2/OutOfProcessRequestHandler/OutOfProcessRequestHandler.vcxproj",
            "src/Servers/IIS/AspNetCoreModuleV2/RequestHandlerLib/RequestHandlerLib.vcxproj",
            "src/Servers/IIS/AspNetCoreModuleV2/gtest/gtest.vcxproj",
        ],
    };

    /// <summary>
    /// Gets the pinned fixtures that the check covers, with whether the oracle stubs the imports that the clone does not have.
    /// aspnetcore imports files that only its build generates (artifacts/bin/GenerateFiles); the accuracy tests stub them the same way.
    /// </summary>
    /// <returns>The name of each fixture and its stub flag.</returns>
    public static TheoryData<string, bool> PinnedFixtures()
    {
        return new TheoryData<string, bool>
        {
            { "sdk", false },
            { "roslyn", false },
            { "aspnetcore", true },
            { "garnet", false },
            { "iot", false },
        };
    }

    [Theory]
    [MemberData(nameof(PinnedFixtures))]
    public void Fixture_LosesNoReferenceMember_AndGainsOnlyReferenceMembers(string name, bool stubMissingImports)
    {
        FixturePin pin = FixtureCatalog.Get(name);
        string solution = FixtureLocator.RequireSolution(name, pin);
        string folder = Path.GetDirectoryName(solution)!;
        var golden = PinnedGolden.Read(name);
        Dictionary<string, string> properties = PropertiesOf(pin, folder);
        using var workspace = new TempWorkspace();

        FilterClosureRun run = FilterClosures.Of(solution, golden.Projects, properties, workspace.FullPath);
        Dictionary<string, HashSet<string>> current = run.Closures;

        // The oracle takes the project types of msbuild_closure.py (its scope, which the scope list widens); other entries have no ground truth.
        IReadOnlyList<string> oracleStarts = [.. golden.Projects.Where(IsOracleProject)];
        IReadOnlyDictionary<string, IReadOnlyList<string>> reference = MsBuildOracle.ClosuresOf(
            folder,
            Path.GetFileName(solution),
            oracleStarts,
            properties,
            stubMissingImports,
            workspace.FullPath,
            [UnionSpec],
            allowIncomplete: true);

        ClosureComparison comparison = Compare(golden, current, reference, run.OperatingSystemEdges);
        output.WriteLine($"{name}: {golden.Projects.Count} starts ({comparison.OutOfScope} out of the oracle's scope, "
            + $"{comparison.NotEvaluatedStarts.Count} in scope without a reference: {string.Join(", ", comparison.NotEvaluatedStarts)}), "
            + $"0.2.0 members {comparison.GoldenMembers}, "
            + $"now {comparison.CurrentMembers}, gained {comparison.Gained}, gained and not explained {comparison.Unexplained.Count}, "
            + $"lost and in the reference {comparison.Lost.Count}");
        IReadOnlyList<string> expectedUnevaluated = KnownUnevaluated.TryGetValue(name, out string[]? known) ? known : [];
        comparison.NotEvaluatedStarts.Order(StringComparer.Ordinal).ToList().ShouldBe(
            expectedUnevaluated.Order(StringComparer.Ordinal).ToList(),
            "the in-scope starts without a reference must be the ones named in KnownUnevaluated, or the check says nothing about them");
        comparison.Lost.Take(ReportedExamples).ShouldBeEmpty(string.Join(Environment.NewLine, comparison.Lost.Take(ReportedExamples)));
        comparison.Unexplained.Take(ReportedExamples).ShouldBeEmpty(string.Join(Environment.NewLine, comparison.Unexplained.Take(ReportedExamples)));
    }

    /// <summary>
    /// Compares the closure of every start with the 0.2.0 closure and with the reference closure.
    /// </summary>
    private static ClosureComparison Compare(
        PinnedGolden golden,
        Dictionary<string, HashSet<string>> current,
        IReadOnlyDictionary<string, IReadOnlyList<string>> reference,
        IReadOnlyList<OperatingSystemEdge> edges)
    {
        var comparison = new ClosureComparison();
        foreach (int index in golden.Closures.Keys.Order())
        {
            string start = golden.Projects[index];
            if (!IsOracleProject(start))
            {
                comparison.OutOfScope++;
                continue;
            }

            if (!reference.TryGetValue(start, out IReadOnlyList<string>? members))
            {
                comparison.NotEvaluatedStarts.Add(start);
                continue;
            }

            HashSet<string> before = golden.MembersOf(index);
            HashSet<string> now = current[start];
            var want = members.ToHashSet(StringComparer.Ordinal);
            comparison.GoldenMembers += before.Count;
            comparison.CurrentMembers += now.Count;
            foreach (string member in before.Where(member => !now.Contains(member) && want.Contains(member)))
            {
                comparison.Lost.Add($"{start} loses {member}");
            }

            foreach (string member in now.Where(member => !before.Contains(member)))
            {
                comparison.Gained++;
                if (!GainExplanation.IsExplained(start, member, want, current, edges))
                {
                    comparison.Unexplained.Add($"{start} gains {member}");
                }
            }
        }

        return comparison;
    }

    private static bool IsOracleProject(string project)
    {
        return OracleExtensions.Any(extension => project.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
    }

    private static Dictionary<string, string> PropertiesOf(FixturePin pin, string folder)
    {
        // The pin writes RepoRoot as ".", the solution folder; the oracle and the CLI need the folder with a trailing separator.
        return pin.Properties.ToDictionary(
            pair => pair.Key,
            pair => string.Equals(pair.Value, RepoRootValue, StringComparison.Ordinal) ? folder + Path.DirectorySeparatorChar : pair.Value,
            StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The totals of one comparison, and the pairs that break the contract.
    /// </summary>
    private sealed class ClosureComparison
    {
        public List<string> Lost { get; } = [];

        public List<string> Unexplained { get; } = [];

        public int OutOfScope
        {
            get; set;
        }

        public List<string> NotEvaluatedStarts { get; } = [];

        public int GoldenMembers
        {
            get; set;
        }

        public int CurrentMembers
        {
            get; set;
        }

        public int Gained
        {
            get; set;
        }
    }
}
