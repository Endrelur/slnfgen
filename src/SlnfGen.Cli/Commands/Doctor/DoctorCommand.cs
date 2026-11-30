using SlnfGen.Cli.Commands.Shared;
using SlnfGen.Cli.Composition;
using SlnfGen.Cli.Rendering;
using SlnfGen.Cli.Rendering.Doctor;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Results;
using System.ComponentModel;

namespace SlnfGen.Cli.Commands.Doctor;

/// <summary>
/// Checks the configuration, solutions and filters for problems, without writing any file.
/// </summary>
[Description("Checks the configuration, solutions and filters for problems, without writing any file.")]
internal sealed class DoctorCommand(
    IDoctorUseCase useCase,
    IEnumerable<IDoctorReportRenderer> reportRenderers,
    ICommandRuntime runtime)
    : CliCommand<DoctorSettings>(runtime)
{
    private const string ChecksLabel = "Running the doctor checks";

    /// <summary>
    /// Runs the doctor use case, shows its progress, and renders the report or the failure.
    /// </summary>
    /// <param name="settings">The parsed settings.</param>
    /// <param name="cancellationToken">Stops the run when the user cancels it.</param>
    /// <returns>The exit code.</returns>
    protected override int Perform(DoctorSettings settings, CancellationToken cancellationToken)
    {
        DoctorRequest request = settings.ToRequest();
        Result<DoctorReport> result = Runtime.RunWithProgress(
            settings.ProgressOptions,
            ChecksLabel,
            () => useCase.Execute(request, cancellationToken));

        return result.Match(
            onSuccess: report => RenderReport(report, settings),
            onFailure: error => ReportFailure(error, settings.Format, cancellationToken));
    }

    private int RenderReport(DoctorReport report, DoctorSettings settings)
    {
        IDoctorReportRenderer renderer = FormatSelection.Pick(reportRenderers, settings.Format);
        renderer.Render(report, settings.ReportOptions);
        return ExitCodes.ForDoctorReport(report);
    }
}
