using BenchmarkDotNet.Attributes;
using SlnfGen.Benchmarks.Support;
using SlnfGen.Cli.Rendering.Json;
using SlnfGen.Contracts.Generate;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;

namespace SlnfGen.Benchmarks;

/// <summary>
/// Measures one whole generate run in process, built with the same composition the program uses, and the JSON rendering
/// of its report. The run writes the four standard filters into a scratch folder, so after the first call the files are
/// unchanged, which is the steady state a repeated run sees.
/// </summary>
[MemoryDiagnoser]
[SuppressMessage("Design", "CA1515", Justification = "BenchmarkDotNet generates a runner that refers to each benchmark class, so the class must be public.")]
public class GenerateRunBenchmarks
{
    private GenerateRunner runner = null!;
    private GenerationReport report = null!;

    /// <summary>
    /// Gets or sets the fixture to generate for: sdk, roslyn or aspnetcore.
    /// </summary>
    [Params("sdk", "roslyn", "aspnetcore")]
    public string Repo { get; set; } = "sdk";

    /// <summary>
    /// Gets or sets the number of project readers. One is the default single-threaded run.
    /// </summary>
    [Params(1, 4)]
    public int Parallelism { get; set; } = 1;

    /// <summary>
    /// Writes the standard configuration, composes the application, and runs generate once so the report is available for
    /// the rendering benchmark.
    /// </summary>
    [GlobalSetup]
    public void Setup()
    {
        string configPath = BenchmarkWorkspace.WriteStandardConfig(FixtureFiles.Get(Repo));
        runner = new GenerateRunner(configPath);
        report = runner.Run(parallelism: 1);
    }

    /// <summary>
    /// Runs generate for the standard configuration and returns the number of filters in the report.
    /// </summary>
    /// <returns>The number of filters that the run produced.</returns>
    [Benchmark]
    public int GenerateStandardFilters()
    {
        return runner.Run(Parallelism).Filters.Count;
    }

    /// <summary>
    /// Renders the report of a run as the JSON document that <c>generate --format json</c> prints.
    /// </summary>
    /// <returns>The length of the JSON text.</returns>
    [Benchmark]
    public int RenderJsonReport()
    {
        var document = GenerateJsonDocument.From(report);
        return JsonSerializer.Serialize(document, CliJsonContext.Default.GenerateJsonDocument).Length;
    }
}
