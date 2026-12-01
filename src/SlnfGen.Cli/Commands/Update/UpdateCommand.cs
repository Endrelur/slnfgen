using SlnfGen.Cli.Commands.Shared;
using SlnfGen.Cli.Composition;
using SlnfGen.Cli.Rendering;
using SlnfGen.Cli.Rendering.Update;
using SlnfGen.Contracts.Update;
using SlnfGen.Domain.Results;
using System.ComponentModel;

namespace SlnfGen.Cli.Commands.Update;

/// <summary>
/// Installs the latest stable release of slnfgen in place, or a version the user names, and reports what it did.
/// </summary>
[Description("Installs the latest stable release of slnfgen in place, or reports whether a newer release exists.")]
internal sealed class UpdateCommand(
    IUpdateUseCase useCase,
    IEnumerable<IUpdateReportRenderer> reportRenderers,
    ICommandRuntime runtime)
    : CliCommand<UpdateSettings>(runtime)
{
    private const string CheckingLabel = "Checking for updates";

    /// <summary>
    /// Builds the request from the running version and the options, then runs the update use case.
    /// </summary>
    /// <param name="settings">The parsed settings.</param>
    /// <param name="cancellationToken">Stops the run when the user cancels it.</param>
    /// <returns>The exit code.</returns>
    protected override int Perform(UpdateSettings settings, CancellationToken cancellationToken)
    {
        Result<UpdateRequest> request = ApplicationVersion.Current().Bind(settings.ToRequest);
        return request.Match(
            onSuccess: value => RunUpdate(value, settings, cancellationToken),
            onFailure: error => ReportFailure(error, settings.Format, cancellationToken));
    }

    private int RunUpdate(UpdateRequest request, UpdateSettings settings, CancellationToken cancellationToken)
    {
        return RunWithReport(
            options: settings.ProgressOptions,
            label: CheckingLabel,
            work: () => useCase.Execute(request, cancellationToken),
            format: settings.Format,
            onSuccess: report => RenderReport(report, settings),
            cancellationToken: cancellationToken);
    }

    private int RenderReport(UpdateReport report, UpdateSettings settings)
    {
        IUpdateReportRenderer renderer = FormatSelection.Pick(reportRenderers, settings.Format);
        renderer.Render(report, settings.ReportOptions);
        return ExitCodes.ForUpdateReport(report, settings.Check);
    }
}
