using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using System.Text.Json.Nodes;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks the evidence of the JSON output for the findings that carry it, and that the details and the text output do not change
/// (spec scenarios 26, 37, 43 to 48 and 57). The golden files were written by the 0.2.0 release.
/// </summary>
public sealed class EvidenceEndToEndTests : IDisposable
{
    private const string Solution = "App.slnx";
    private readonly TempDirectory folder = new();
    private readonly string work;

    /// <summary>
    /// Copies the fixture, a solution with a missing import, an unsupported function, an undefined property and an unreadable project.
    /// </summary>
    public EvidenceEndToEndTests()
    {
        work = Path.Combine(folder.FullPath, "work");
        CopyDirectory(FixtureFolder(), work);
    }

    /// <summary>
    /// Removes the copies that the test wrote.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Fact]
    public void JsonFindings_WithoutTheEvidence_EqualTheZeroTwoZeroGolden()
    {
        List<string> actual = FindingsWithoutEvidence(GenerateJson(Copy("main")));

        List<string> golden = FindingsWithoutEvidence(File.ReadAllText(GoldenPath("gen-020.json")));
        actual.ShouldBe(golden);
    }

    [Fact]
    public void JsonFindings_CarryTheEvidenceOfTheirKinds_WithTheFieldsOfTheDesign()
    {
        JsonObject document = JsonNode.Parse(GenerateJson(Copy("main")))!.AsObject();
        JsonArray findings = document["findings"]!.AsArray();

        JsonArray missingRepoRoot = EvidenceOf(findings, "GEN007");
        missingRepoRoot.Count.ShouldBe(2);
        JsonObject repoRoot = missingRepoRoot.Select(node => node!.AsObject()).Single(item => string.Equals(ItemText(item, "properties"), "[\"RepoRoot\"]", StringComparison.Ordinal));
        repoRoot["kind"]!.GetValue<string>().ShouldBe("undefinedProperty");
        repoRoot["file"]!.GetValue<string>().ShouldBe("src/A/A.csproj");
        repoRoot["line"]!.GetValue<int>().ShouldBe(3);
        repoRoot["projectCount"]!.GetValue<int>().ShouldBe(1);
        repoRoot["truncated"]!.GetValue<bool>().ShouldBeFalse();
        ItemText(repoRoot, "sites").ShouldBe("[{\"file\":\"src/A/A.csproj\",\"line\":3}]");
        repoRoot["siteCount"]!.GetValue<int>().ShouldBe(1);
        ItemText(repoRoot, "projects").ShouldBe("[\"src/A/A.csproj\"]");
        // The unfilled fields are written as null, not left out: function and dimension.
        repoRoot.ContainsKey("function").ShouldBeTrue();
        repoRoot["function"].ShouldBeNull();
        repoRoot.ContainsKey("dimension").ShouldBeTrue();
        repoRoot["dimension"].ShouldBeNull();
        repoRoot.ContainsKey("under").ShouldBeFalse();

        JsonArray unsupported = EvidenceOf(findings, "GEN006", "unsupportedFunction");
        unsupported.Count.ShouldBe(2);
        JsonObject reference = unsupported.Select(node => node!.AsObject()).Single(item => item["line"]!.GetValue<int>() == 6);
        reference["function"]!.GetValue<string>().ShouldBe("MSBuild::Unsupported");
        ItemText(reference, "edges").ShouldBe("[{\"from\":\"src/A/A.csproj\",\"to\":\"src/C/C.csproj\"}]");
        reference["edgeCount"]!.GetValue<int>().ShouldBe(1);

        JsonArray unreadImport = EvidenceOf(findings, "GEN006", "unreadImport");
        unreadImport.Count.ShouldBe(1);
        unreadImport[0]!["file"]!.GetValue<string>().ShouldBe("src/C/missing/Common.props");

        JsonArray unreadable = EvidenceOf(findings, "GEN003");
        unreadable.Count.ShouldBe(1);
        unreadable[0]!["kind"]!.GetValue<string>().ShouldBe("unreadableProject");
        unreadable[0]!["file"]!.GetValue<string>().ShouldBe("src/D/D.csproj");

        findings.Select(node => node!.AsObject()).Single(item => string.Equals(item["id"]!.GetValue<string>(), "GEN001", StringComparison.Ordinal)).ContainsKey("evidence").ShouldBeFalse();
    }

    [Fact]
    public void JsonOutput_IsIdentical_WithParallelAndWithout()
    {
        string serialRoot = Path.Combine(folder.FullPath, "serial");
        string parallelRoot = Path.Combine(folder.FullPath, "parallel");
        CopyDirectory(FixtureFolder(), serialRoot);
        CopyDirectory(FixtureFolder(), parallelRoot);

        string serial = GenerateJson(serialRoot);
        string parallel = GenerateJson(parallelRoot, "--parallel", "2");

        parallel.ShouldBe(serial);
    }

    [Fact]
    public void TextOutput_NeverShowsTheEvidence_WithOrWithoutVerbose()
    {
        string golden = File.ReadAllText(GoldenPath("gen-020-v.txt"));

        string verbose = GenerateText(Copy("verbose"), "-v");
        string plain = GenerateText(Copy("plain"));

        FindingLines(verbose).ShouldBe(FindingLines(golden));
        FindingLines(plain).ShouldBe(FindingLines(File.ReadAllText(GoldenPath("gen-020.txt"))));
        verbose.ShouldNotContain("projectCount");
        plain.ShouldNotContain("projectCount");
    }

    [Fact]
    public void Evidence_OfAFileOutsideTheSolution_NamesThePathOnly()
    {
        string root = Path.Combine(folder.FullPath, "outside-case");
        WriteSolution(root, new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["src/A/A.csproj"] = "<Project Sdk=\"Microsoft.NET.Sdk\"><Import Project=\"../../../outside/Missing.props\" /></Project>",
        });

        string json = GenerateJson(root);

        JsonArray evidence = EvidenceOf(JsonNode.Parse(json)!["findings"]!.AsArray(), "GEN006", "unreadImport");
        evidence.Count.ShouldBe(1);
        JsonObject element = evidence[0]!.AsObject();
        element["file"]!.GetValue<string>().ShouldEndWith("outside/Missing.props");
        string text = element.ToJsonString();
        text.ShouldNotContain("No such file");
        text.ShouldNotContain("could not");
    }

    [Fact]
    public void Evidence_OfAFileReachedThroughASymbolicLink_NamesThePathOnly()
    {
        string root = Path.Combine(folder.FullPath, "link-case");
        string target = Path.Combine(folder.FullPath, "outside-dir");
        Directory.CreateDirectory(target);
        WriteSolution(root, new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["src/A/A.csproj"] = "<Project Sdk=\"Microsoft.NET.Sdk\"><Import Project=\"link.props\" /></Project>",
        });
        string link = Path.Combine(root, "src", "A", "link.props");
        try
        {
            // A link to a folder is not a regular file, so the import is unreadable and the evidence names only the link.
            // On Windows a link to a folder is a directory link, which only Directory.CreateSymbolicLink makes.
            Directory.CreateSymbolicLink(link, target);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            Assert.Skip("symbolic links cannot be created here: " + exception.Message);
        }

        string json = GenerateJson(root);

        JsonArray evidence = EvidenceOf(JsonNode.Parse(json)!["findings"]!.AsArray(), "GEN006", "unreadImport");
        evidence.Count.ShouldBe(1);
        JsonObject element = evidence[0]!.AsObject();
        element["file"]!.GetValue<string>().ShouldBe("src/A/link.props");
        string text = element.ToJsonString();
        text.ShouldNotContain(target);
        text.ShouldNotContain("regular");
        text.ShouldNotContain("symbolic");
    }

    [Fact]
    public void MissingIncludeReference_IsAGen002WithAnUnsupportedConstructElement()
    {
        string root = Path.Combine(folder.FullPath, "gen002-case");
        WriteSolution(root, new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["src/A/A.csproj"] = "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <ItemGroup>\n    <ProjectReference />\n  </ItemGroup>\n</Project>\n",
        });

        string json = GenerateJson(root);

        JsonArray evidence = EvidenceOf(JsonNode.Parse(json)!["findings"]!.AsArray(), "GEN002");
        evidence.Count.ShouldBe(1);
        JsonObject element = evidence[0]!.AsObject();
        element["kind"]!.GetValue<string>().ShouldBe("unsupportedConstruct");
        element["file"]!.GetValue<string>().ShouldBe("src/A/A.csproj");
        element["line"]!.GetValue<int>().ShouldBe(3);
    }

    [Fact]
    public void OSArchitecture_IsAnUnsupportedFunctionNamedInTheEvidence()
    {
        string root = Path.Combine(folder.FullPath, "arch-case");
        WriteSolution(root, new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["src/A/A.csproj"] = "<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup Condition=\"$([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture) == 'X64'\"><ProjectReference Include=\"../B/B.csproj\" /></ItemGroup></Project>",
            ["src/B/B.csproj"] = "<Project Sdk=\"Microsoft.NET.Sdk\" />",
        });

        string json = GenerateJson(root);

        JsonArray evidence = EvidenceOf(JsonNode.Parse(json)!["findings"]!.AsArray(), "GEN006", "unsupportedFunction");
        evidence.Count.ShouldBeGreaterThan(0);
        evidence.Any(node => string.Equals(node!["function"]!.GetValue<string>(), "System.Runtime.InteropServices.RuntimeInformation::OSArchitecture", StringComparison.Ordinal)).ShouldBeTrue();
        ItemText(evidence[0]!.AsObject(), "edges").ShouldBe("[{\"from\":\"src/A/A.csproj\",\"to\":\"src/B/B.csproj\"}]");
    }

    [Fact]
    public void WildcardImportWithTooManySegments_IsAWildcardLimitWithThePattern()
    {
        string pattern = "*" + string.Concat(Enumerable.Repeat("/a", 65)) + "/x.props";
        string root = Path.Combine(folder.FullPath, "wildcard-case");
        WriteSolution(root, new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["src/A/A.csproj"] = $"<Project Sdk=\"Microsoft.NET.Sdk\"><Import Project=\"{pattern}\" /></Project>",
        });

        string json = GenerateJson(root);

        JsonArray evidence = EvidenceOf(JsonNode.Parse(json)!["findings"]!.AsArray(), "GEN006", "wildcardLimit");
        evidence.Count.ShouldBe(1);
        ItemText(evidence[0]!.AsObject(), "properties").ShouldBe($"[\"{pattern}\"]");
    }

    [Fact]
    public void OperatingSystemEdge_IsAGen010WithTheEdgeAndTheSystems()
    {
        string root = Path.Combine(folder.FullPath, "os-case");
        WriteSolution(root, new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["src/A/A.csproj"] = "<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup><ProjectReference Include=\"../B/B.csproj\" Condition=\"$([MSBuild]::IsOSPlatform('windows'))\" /></ItemGroup></Project>",
            ["src/B/B.csproj"] = "<Project Sdk=\"Microsoft.NET.Sdk\" />",
        });

        string json = GenerateJson(root);

        JsonArray evidence = EvidenceOf(JsonNode.Parse(json)!["findings"]!.AsArray(), "GEN010");
        evidence.Count.ShouldBe(1);
        JsonObject element = evidence[0]!.AsObject();
        element["kind"]!.GetValue<string>().ShouldBe("operatingSystemEdge");
        ItemText(element, "edges").ShouldBe("[{\"from\":\"src/A/A.csproj\",\"to\":\"src/B/B.csproj\"}]");
        ItemText(element, "dimension").ShouldBe("{\"name\":\"operatingSystem\",\"values\":[\"windows\"]}");
    }

    [Fact]
    public void WebSiteEntry_IsASolutionEntryEvidenceOfTheSolutionFile()
    {
        string root = Path.Combine(folder.FullPath, "site-case");
        WriteSolution(root, new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["src/A/A.csproj"] = "<Project Sdk=\"Microsoft.NET.Sdk\" />",
        }, extraEntries: "  <Project Path=\"http://localhost:3961\" />\n");

        string json = GenerateJson(root);

        JsonArray evidence = EvidenceOf(JsonNode.Parse(json)!["findings"]!.AsArray(), "GEN008");
        evidence.Count.ShouldBe(1);
        evidence[0]!["kind"]!.GetValue<string>().ShouldBe("solutionEntry");
        evidence[0]!["file"]!.GetValue<string>().ShouldBe(Solution);
    }

    [Fact]
    public void SdkNotRead_IsSdkNotReadEvidenceWithTheUndefinedPropertiesAfterIt()
    {
        string root = Path.Combine(folder.FullPath, "sdk-case");
        WriteSolution(root, new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["src/A/A.csproj"] = "<Project Sdk=\"Microsoft.DotNet.Arcade.Sdk\"><ItemGroup><ProjectReference Include=\"$(RepoRoot)/src/B/B.csproj\" /></ItemGroup></Project>",
            ["src/B/B.csproj"] = "<Project Sdk=\"Microsoft.NET.Sdk\" />",
        }, globalJson: "{ \"msbuild-sdks\": { \"Microsoft.DotNet.Arcade.Sdk\": \"10.0.0\" } }");

        string json = GenerateJson(root);

        JsonArray evidence = EvidenceOf(JsonNode.Parse(json)!["findings"]!.AsArray(), "GEN009");
        evidence.Count.ShouldBe(1);
        evidence[0]!["kind"]!.GetValue<string>().ShouldBe("sdkNotRead");
        ItemText(evidence[0]!.AsObject(), "properties").ShouldBe("[\"RepoRoot\"]");
    }

    private string Copy(string name)
    {
        string root = Path.Combine(folder.FullPath, name);
        CopyDirectory(FixtureFolder(), root);
        return root;
    }

    private static string FixtureFolder()
    {
        return Path.Combine(AppContext.BaseDirectory, "Fixtures", "Evidence");
    }

    private static string GoldenPath(string name)
    {
        return Path.Combine(FixtureFolder(), "golden", name);
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (string file in Directory.GetFiles(source))
        {
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
        }

        foreach (string directory in Directory.GetDirectories(source).Where(name => !string.Equals(Path.GetFileName(name), "golden", StringComparison.Ordinal)))
        {
            CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
        }
    }

    private static void WriteSolution(string root, IReadOnlyDictionary<string, string> projects, string? extraEntries = null, string? globalJson = null)
    {
        Directory.CreateDirectory(root);
        string entries = string.Concat(projects.Keys.Select(path => $"  <Project Path=\"{path}\" />\n"));
        File.WriteAllText(Path.Combine(root, Solution), $"<Solution>\n{entries}{extraEntries}</Solution>\n");
        foreach ((string path, string content) in projects)
        {
            string full = Path.Combine(root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, content);
        }

        if (globalJson is not null)
        {
            File.WriteAllText(Path.Combine(root, "global.json"), globalJson);
        }

        string first = projects.Keys.First();
        File.WriteAllText(
            Path.Combine(root, "slnfgen.json"),
            $"{{ \"solution\": \"{Solution}\", \"filters\": [ {{ \"name\": \"all\", \"output\": {{ \"directory\": \"filters\" }}, \"include\": [ {{ \"project\": \"{first}\", \"withDependencies\": true }} ] }} ] }}");
    }

    private static string GenerateJson(string root, params string[] extra)
    {
        return Generate(root, ["--format", "json", "--no-animation", .. extra]);
    }

    private static string GenerateText(string root, params string[] extra)
    {
        var host = CliTestHost.WithRealUseCases();
        host.Run(["generate", Path.Combine(root, "slnfgen.json"), "--no-animation", .. extra]);
        return GoldenOutput.WithFolder(host.Console.Output, root);
    }

    private static string Generate(string root, string[] options)
    {
        var host = CliTestHost.WithRealUseCases();
        host.Run(["generate", Path.Combine(root, "slnfgen.json"), .. options]);
        return GoldenOutput.WithFolder(host.RawOutput.Text, root);
    }

    private static List<string> FindingsWithoutEvidence(string json)
    {
        JsonArray findings = JsonNode.Parse(json)!["findings"]!.AsArray();
        return [.. findings.Select(node =>
        {
            JsonObject copy = JsonNode.Parse(node!.ToJsonString())!.AsObject();
            copy.Remove("evidence");
            return GoldenOutput.Normalise(copy.ToJsonString());
        })];
    }

    private static List<string> FindingLines(string text)
    {
        return [.. text.Split('\n').Select(line => GoldenOutput.Normalise(line.TrimEnd())).Where(line => line.StartsWith("GEN", StringComparison.Ordinal) || line.StartsWith("    ", StringComparison.Ordinal))];
    }

    private static JsonArray EvidenceOf(JsonArray findings, string id, string? kind = null)
    {
        JsonArray result = [];
        foreach (JsonObject finding in findings.Select(node => node!.AsObject()).Where(item => string.Equals(item["id"]!.GetValue<string>(), id, StringComparison.Ordinal)))
        {
            foreach (JsonNode? element in finding["evidence"]!.AsArray())
            {
                if (kind is null || string.Equals(element!["kind"]!.GetValue<string>(), kind, StringComparison.Ordinal))
                {
                    result.Add(JsonNode.Parse(element!.ToJsonString()));
                }
            }
        }

        return result;
    }

    private static string ItemText(JsonObject item, string key)
    {
        return item[key]?.ToJsonString() ?? "null";
    }
}
