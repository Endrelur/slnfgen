using SlnfGen.Cli.Commands.Shared;
using SlnfGen.Cli.Composition;
using SlnfGen.Cli.Host;
using SlnfGen.Cli.Rendering;
using SlnfGen.Cli.Rendering.Generate;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Results;
using System.ComponentModel;

namespace SlnfGen.Cli.Commands.Generate;

/// <summary>
/// Generates the solution filters that the configuration describes, and reports what changed.
/// </summary>
[Description("Generates the solution filters that the configuration describes, and reports what changed.")]
internal sealed class GenerateCommand(
    IGenerateFiltersUseCase useCase,
    IEnumerable<IGenerateReportRenderer> reportRenderers,
    ICliEnvironment environment,
    ICommandRuntime runtime)
    : CliCommand<GenerateSettings>(runtime)
{
    private const string LoadingLabel = "Loading the configuration and the solution";

    /// <summary>
    /// Runs the generate use case, shows its progress, and renders the report or the failure.
    /// </summary>
    /// <param name="settings">The parsed settings.</param>
    /// <param name="cancellationToken">Stops the run when the user cancels it.</param>
    /// <returns>The exit code.</returns>
    protected override int Perform(GenerateSettings settings, CancellationToken cancellationToken)
    {
        GenerateRequest request = settings.ToRequest(environment.ProcessorCount);
        Result<GenerationReport> result = Runtime.RunWithProgress(
            settings.ProgressOptions,
            LoadingLabel,
            () => useCase.Execute(request, cancellationToken));

        return result.Match(
            onSuccess: report => RenderReport(report, settings),
            onFailure: error => ReportFailure(error, settings.Format, cancellationToken));
    }

    private int RenderReport(GenerationReport report, GenerateSettings settings)
    {
        IGenerateReportRenderer renderer = FormatSelection.Pick(reportRenderers, settings.Format);
        renderer.Render(report, settings.ReportOptions);
        return ExitCodes.ForGenerateReport(report, checkOnly: settings.Check);
    }
}
