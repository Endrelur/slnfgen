using Shouldly;
using SlnfGen.IntegrationTests.Accuracy;
using SlnfGen.IntegrationTests.Support;
using Xunit;

namespace SlnfGen.IntegrationTests;

/// <summary>
/// Checks the five pinned repositories (sdk, roslyn, aspnetcore, garnet and iot) against the reference closure of the union oracle
/// (accuracy-gaps T2, scenario 70). Every project of each solution is a start. The current build writes one filter per start, with
/// its dependencies. Against the 0.2.0 closures committed under Golden/closures-0.2.0, no start loses a member that the reference
/// closure has, and every member that a start gains is in the reference closure of that start.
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
    /// Gets the pinned fixtures that the check covers.
    /// </summary>
    /// <returns>The names of the fixtures.</returns>
    public static TheoryData<string> PinnedFixtures()
    {
        return ["sdk", "roslyn", "aspnetcore", "garnet", "iot"];
    }

    [Theory]
    [MemberData(nameof(PinnedFixtures))]
    public void Fixture_LosesNoReferenceMember_AndGainsOnlyReferenceMembers(string name)
    {
        FixturePin pin = FixtureCatalog.Get(name);
        string solution = FixtureLocator.RequireSolution(name, pin);
        string folder = Path.GetDirectoryName(solution)!;
        var golden = PinnedGolden.Read(name);
        Dictionary<string, string> properties = PropertiesOf(pin, folder);
        using var workspace = new TempWorkspace();

        Dictionary<string, HashSet<string>> current = FilterClosures.Of(solution, golden.Projects, properties, workspace.FullPath);

        // The oracle takes the project types of msbuild_closure.py (its scope, which T9 widens); other entries have no ground truth.
        IReadOnlyList<string> oracleStarts = [.. golden.Projects.Where(IsOracleProject)];
        IReadOnlyDictionary<string, IReadOnlyList<string>> reference = MsBuildOracle.ClosuresOf(
            folder,
            Path.GetFileName(solution),
            oracleStarts,
            properties,
            stubMissingImports: false,
            workspace.FullPath,
            [UnionSpec],
            allowIncomplete: true);

        ClosureComparison comparison = Compare(golden, current, reference);
        output.WriteLine($"{name}: {golden.Projects.Count} starts ({comparison.WithoutReference} without a reference), "
            + $"0.2.0 members {comparison.GoldenMembers}, now {comparison.CurrentMembers}, gained {comparison.Gained}, "
            + $"gained and not in the reference {comparison.Unexplained.Count}, lost and in the reference {comparison.Lost.Count}");
        comparison.Lost.Take(ReportedExamples).ShouldBeEmpty(string.Join(Environment.NewLine, comparison.Lost.Take(ReportedExamples)));
        comparison.Unexplained.Take(ReportedExamples).ShouldBeEmpty(string.Join(Environment.NewLine, comparison.Unexplained.Take(ReportedExamples)));
    }

    /// <summary>
    /// Compares the closure of every start with the 0.2.0 closure and with the reference closure.
    /// </summary>
    private static ClosureComparison Compare(
        PinnedGolden golden,
        Dictionary<string, HashSet<string>> current,
        IReadOnlyDictionary<string, IReadOnlyList<string>> reference)
    {
        var comparison = new ClosureComparison();
        foreach (int index in golden.Closures.Keys.Order())
        {
            string start = golden.Projects[index];
            if (!reference.TryGetValue(start, out IReadOnlyList<string>? members))
            {
                // Outside the oracle's scope, or not evaluated by MSBuild (its SDK is not in the package folder): no ground truth.
                comparison.WithoutReference++;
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
                if (!want.Contains(member))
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

        public int WithoutReference
        {
            get; set;
        }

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
