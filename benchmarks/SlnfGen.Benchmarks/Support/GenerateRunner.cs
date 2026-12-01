using Microsoft.Extensions.DependencyInjection;
using SlnfGen.Cli.Composition;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Results;

namespace SlnfGen.Benchmarks.Support;

/// <summary>
/// Runs generate in process through the same composition the program uses, so that a benchmark or a guard measures the
/// real pipeline and not a copy of its wiring.
/// </summary>
internal sealed class GenerateRunner(string configPath)
{
    private readonly IGenerateFiltersUseCase useCase = new ServiceCollection()
        .AddSlnfGen()
        .BuildServiceProvider()
        .GetRequiredService<IGenerateFiltersUseCase>();

    /// <summary>
    /// Runs generate for the configuration with the given number of project readers.
    /// </summary>
    /// <param name="parallelism">The number of readers. One is the default single-threaded run.</param>
    /// <returns>The report of the run.</returns>
    public GenerationReport Run(int parallelism)
    {
        var request = new GenerateRequest(
            ConfigPath: configPath,
            DryRun: false,
            ShowDiff: false,
            CheckOnly: false,
            Parallelism: parallelism);
        Result<GenerationReport> result = useCase.Execute(request, CancellationToken.None);
        if (!result.TryGetValue(out GenerationReport? report))
        {
            throw new InvalidOperationException($"Generate failed for '{configPath}'.");
        }

        return report;
    }
}
