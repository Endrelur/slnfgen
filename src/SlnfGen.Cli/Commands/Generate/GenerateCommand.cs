using SlnfGen.Cli.Commands.Shared;
using SlnfGen.Cli.Composition;
using SlnfGen.Cli.Host;
using SlnfGen.Cli.Rendering;
using SlnfGen.Cli.Rendering.Generate;
using SlnfGen.Contracts.Generate;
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
        return RunWithReport(
            options: settings.ProgressOptions,
            label: LoadingLabel,
            work: () => useCase.Execute(request, cancellationToken),
            format: settings.Format,
            onSuccess: report => RenderReport(report, settings),
            cancellationToken: cancellationToken);
    }

    private int RenderReport(GenerationReport report, GenerateSettings settings)
    {
        IGenerateReportRenderer renderer = FormatSelection.Pick(reportRenderers, settings.Format);
        renderer.Render(report, settings.ReportOptions);
        return ExitCodes.ForGenerateReport(report, checkOnly: settings.Check);
    }
}
