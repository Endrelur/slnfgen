using SlnfGen.IntegrationTests.Support;
using System.Text.Json;

namespace SlnfGen.IntegrationTests.Accuracy;

/// <summary>
/// Runs the CLI with one filter per sampled project, then compares every filter's closure with the MSBuild closure of the same
/// project. The configuration is written as the integration scenarios write it, with properties relative to the configuration.
/// </summary>
internal static class AccuracyMeasurement
{
    private const string FiltersFolder = "filters";
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    /// <summary>
    /// Measures one repository.
    /// </summary>
    /// <param name="repository">The fixture name, such as garnet.</param>
    /// <param name="extraProperties">Properties to add to the configuration and to the oracle, such as TargetFramework.</param>
    /// <param name="stubMissingImports">Whether the oracle stubs the imports that are missing from the checkout.</param>
    /// <returns>The comparison of every sampled project.</returns>
    public static RepositoryAccuracy Measure(
        string repository,
        IReadOnlyDictionary<string, string>? extraProperties = null,
        bool stubMissingImports = false)
    {
        FixturePin pin = FixtureCatalog.Get(repository);
        string solutionPath = FixtureLocator.RequireSolution(repository, pin);
        string repositoryRoot = Path.GetDirectoryName(solutionPath) ?? string.Empty;
        AccuracyRepository samples = AccuracySamples.Of(repository);
        IReadOnlyDictionary<string, string> extras =
            extraProperties ?? new Dictionary<string, string>(StringComparer.Ordinal);

        using TempWorkspace workspace = new();
        Dictionary<string, string> configProperties = ConfigPropertyPaths.Of(pin, solutionPath, workspace.FullPath);
        foreach (KeyValuePair<string, string> extra in extras)
        {
            configProperties[extra.Key] = extra.Value;
        }

        string configPath = Path.Combine(workspace.FullPath, "slnfgen.json");
        WriteSampleConfig(configPath, solutionPath, samples, configProperties);
        CliRun generated = CliRunner.Run(["generate", configPath, "--format", "json", "--no-animation"]);
        if (generated.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"generate exited {generated.ExitCode} for {repository}: {generated.StandardError}");
        }

        var starts = samples.Samples.Select(sample => sample.Project).ToList();
        IReadOnlyDictionary<string, IReadOnlyList<string>> truth = MsBuildOracle.ClosuresOf(
            repositoryRoot,
            samples.Solution,
            starts,
            OracleProperties(pin, repositoryRoot, extras),
            stubMissingImports,
            workspace.FullPath);

        List<SampleComparison> comparisons = new(samples.Samples.Count);
        for (int index = 0; index < samples.Samples.Count; index++)
        {
            AccuracySample sample = samples.Samples[index];
            string filterPath = Path.Combine(workspace.FullPath, FiltersFolder, FilterName(index) + ".slnf");
            var found = SlnfFile.Read(filterPath).Solution.Projects.Select(Normalised).ToList();
            comparisons.Add(Compare(sample, found, truth[sample.Project]));
        }

        return new RepositoryAccuracy(repository, comparisons);
    }

    /// <summary>
    /// Gets the name of the filter of one sample, which is also the file name of its .slnf.
    /// </summary>
    /// <param name="index">The position of the sample in the list.</param>
    /// <returns>The filter name.</returns>
    public static string FilterName(int index)
    {
        return $"sample-{index:D2}";
    }

    private static SampleComparison Compare(AccuracySample sample, List<string> found, IReadOnlyList<string> truth)
    {
        HashSet<string> foundSet = new(found, StringComparer.Ordinal);
        HashSet<string> truthSet = new(truth, StringComparer.Ordinal);
        var matched = truth.Where(foundSet.Contains).OrderBy(path => path, StringComparer.Ordinal).ToList();
        var missed = truth.Where(path => !foundSet.Contains(path))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToList();
        var extra = found.Where(path => !truthSet.Contains(path))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToList();
        return new SampleComparison(sample.Project, sample.Kind, truth.Count, matched, missed, extra);
    }

    private static Dictionary<string, string> OracleProperties(
        FixturePin pin,
        string repositoryRoot,
        IReadOnlyDictionary<string, string> extras)
    {
        Dictionary<string, string> properties = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> property in pin.Properties)
        {
            string folder = Path.GetFullPath(Path.Combine(repositoryRoot, property.Value)).Replace('\\', '/');
            properties[property.Key] = folder.EndsWith('/') ? folder : folder + "/";
        }

        foreach (KeyValuePair<string, string> extra in extras)
        {
            properties[extra.Key] = extra.Value;
        }

        return properties;
    }

    private static void WriteSampleConfig(
        string configPath,
        string solutionPath,
        AccuracyRepository samples,
        IReadOnlyDictionary<string, string> properties)
    {
        string configFolder = Path.GetDirectoryName(configPath) ?? string.Empty;
        string solutionFromConfig = Path.GetRelativePath(configFolder, solutionPath).Replace('\\', '/');
        List<object> filters = new(samples.Samples.Count);
        for (int index = 0; index < samples.Samples.Count; index++)
        {
            filters.Add(new
            {
                name = FilterName(index),
                output = new
                {
                    directory = FiltersFolder
                },
                include = new[] { new { project = samples.Samples[index].Project, withDependencies = true } },
            });
        }

        var document = new
        {
            solution = solutionFromConfig,
            properties,
            filters,
        };
        File.WriteAllText(configPath, JsonSerializer.Serialize(document, WriteOptions));
    }

    private static string Normalised(string path)
    {
        return path.Replace('\\', '/');
    }
}
