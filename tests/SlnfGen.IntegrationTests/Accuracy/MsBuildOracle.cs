using SlnfGen.IntegrationTests.Support;
using SlnfGen.TestSupport;
using System.ComponentModel;
using System.Text.Json;
using Xunit;

namespace SlnfGen.IntegrationTests.Accuracy;

/// <summary>
/// Runs scripts/msbuild_closure.py, the MSBuild ground truth, for a list of start projects in one batch, and reads the closure of
/// each start project. The tool writes its JSON outside the repository, and only the closures are read from it.
/// </summary>
internal static class MsBuildOracle
{
    private const string ToolPath = "scripts/msbuild_closure.py";
    private const string PythonCommand = "python3";
    private const int IncompleteExitCode = 1;

    /// <summary>
    /// Tells whether python3 can be started, which the oracle needs.
    /// </summary>
    /// <returns>True when python3 --version exits with zero.</returns>
    public static bool IsAvailable()
    {
        try
        {
            return ProcessRunner.Run(PythonCommand, ["--version"]).ExitCode == 0;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Evaluates the start projects with MSBuild and returns the closure of each one.
    /// </summary>
    /// <param name="repositoryRoot">The fixture folder. The tool reads it and never writes in it.</param>
    /// <param name="solution">The solution, relative to the fixture folder.</param>
    /// <param name="starts">The start projects, relative to the fixture folder.</param>
    /// <param name="properties">The global properties, such as RepoRoot with a trailing separator.</param>
    /// <param name="stubMissingImports">Whether imports that MSBuild reports as missing are replaced by empty placeholders in a scratch copy.</param>
    /// <param name="workspace">The folder that receives the JSON file.</param>
    /// <param name="unions">The union specs, such as Configuration=Debug,Release, or null for one evaluation per start.</param>
    /// <param name="allowIncomplete">Whether a start whose closure MSBuild could not evaluate completely is left out of the result,
    /// instead of failing the test. The caller then names the starts it has no ground truth for.</param>
    /// <returns>The sorted closure of each start project, with forward slashes, keyed by the start project as given.</returns>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> ClosuresOf(
        string repositoryRoot,
        string solution,
        IReadOnlyList<string> starts,
        IReadOnlyDictionary<string, string> properties,
        bool stubMissingImports,
        string workspace,
        IReadOnlyList<string>? unions = null,
        bool allowIncomplete = false)
    {
        string jsonPath = Path.Combine(workspace, "msbuild-closure.json");
        var arguments = new List<string>
        {
            Path.Combine(RepositoryFiles.Root, ToolPath),
            "--repo",
            repositoryRoot,
            "--solution",
            solution,
            "--start",
        };
        arguments.AddRange(starts);
        arguments.Add("--json");
        arguments.Add(jsonPath);
        foreach (KeyValuePair<string, string> property in properties)
        {
            arguments.Add("--property");
            arguments.Add($"{property.Key}={property.Value}");
        }

        foreach (string union in unions ?? [])
        {
            arguments.Add("--union");
            arguments.Add(union);
        }

        if (stubMissingImports)
        {
            arguments.Add("--stub-missing-imports");
        }

        CliRun run = ProcessRunner.Run(PythonCommand, arguments);
        // Exit 1 means that some starts could not be evaluated; those are left out only when the caller allows it.
        bool someIncomplete = allowIncomplete && run.ExitCode == IncompleteExitCode;
        if (run.ExitCode != 0 && !someIncomplete)
        {
            Assert.Fail($"msbuild_closure.py exited {run.ExitCode}: {run.StandardError}{run.StandardOutput}");
        }

        return ReadClosures(jsonPath, allowIncomplete);
    }

    private static Dictionary<string, IReadOnlyList<string>> ReadClosures(string jsonPath, bool allowIncomplete)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(jsonPath));
        var closures = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (JsonProperty start in document.RootElement.GetProperty("closures").EnumerateObject())
        {
            bool complete = start.Value.GetProperty("complete").GetBoolean();
            if (!complete && allowIncomplete)
            {
                continue;
            }

            Assert.True(complete, $"MSBuild could not evaluate every project of the closure of {start.Name}.");
            List<string> members = [];
            foreach (JsonElement member in start.Value.GetProperty("closure").EnumerateArray())
            {
                members.Add(member.GetString() ?? string.Empty);
            }

            members.Sort(StringComparer.Ordinal);
            closures.Add(start.Name, members);
        }

        return closures;
    }
}
