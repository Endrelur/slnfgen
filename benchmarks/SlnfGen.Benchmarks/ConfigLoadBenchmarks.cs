using BenchmarkDotNet.Attributes;
using SlnfGen.Benchmarks.Support;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Configuration;
using System.Diagnostics.CodeAnalysis;

namespace SlnfGen.Benchmarks;

/// <summary>
/// Measures loading the configuration file of a run: parsing the JSON, mapping it to the config model and validating it.
/// </summary>
[MemoryDiagnoser]
[SuppressMessage("Design", "CA1515", Justification = "BenchmarkDotNet generates a runner that refers to each benchmark class, so the class must be public.")]
public class ConfigLoadBenchmarks
{
    private JsonConfigLoader loader = null!;
    private string configPath = string.Empty;

    /// <summary>
    /// Gets or sets the fixture whose standard configuration is loaded: sdk, roslyn or aspnetcore.
    /// </summary>
    [Params("sdk", "roslyn", "aspnetcore")]
    public string Repo { get; set; } = "sdk";

    /// <summary>
    /// Writes the standard configuration for the fixture into a scratch folder.
    /// </summary>
    [GlobalSetup]
    public void Setup()
    {
        loader = new JsonConfigLoader();
        configPath = BenchmarkWorkspace.WriteStandardConfig(FixtureFiles.Get(Repo));
    }

    /// <summary>
    /// Loads and validates the configuration file.
    /// </summary>
    /// <returns>The number of filters in the configuration, or -1 when it fails to load.</returns>
    [Benchmark]
    public int LoadConfig()
    {
        Result<SlnfGenConfig> loaded = loader.Load(configPath);
        return loaded.TryGetValue(out SlnfGenConfig? config) ? config.Filters.Count : -1;
    }
}
