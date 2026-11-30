using SlnfGen.Cli.Commands.Shared;
using SlnfGen.Cli.Composition;
using SlnfGen.Cli.Host;
using SlnfGen.Cli.Rendering;
using SlnfGen.Cli.Rendering.Init;
using SlnfGen.Contracts.Init;
using SlnfGen.Domain.Results;
using System.ComponentModel;

namespace SlnfGen.Cli.Commands.Init;

/// <summary>
/// Creates a starter configuration file that points at a solution.
/// </summary>
[Description("Creates a starter configuration file that points at a solution.")]
internal sealed class InitCommand(
    IInitConfigUseCase useCase,
    IEnumerable<IInitReportRenderer> reportRenderers,
    ICliEnvironment environment,
    ICommandRuntime runtime)
    : CliCommand<InitSettings>(runtime)
{
    /// <summary>
    /// Creates the configuration file and renders the result or the failure.
    /// </summary>
    /// <param name="settings">The parsed settings.</param>
    /// <param name="cancellationToken">Unused: init finishes in one step.</param>
    /// <returns>The exit code.</returns>
    protected override int Perform(InitSettings settings, CancellationToken cancellationToken)
    {
        InitRequest request = settings.ToRequest(environment.WorkingDirectory);
        Result<InitResult> result = useCase.Execute(request);

        return result.Match(
            onSuccess: created => RenderCreated(created, settings),
            onFailure: error => ReportFailure(error, settings.Format, cancellationToken));
    }

    private int RenderCreated(InitResult created, InitSettings settings)
    {
        IInitReportRenderer renderer = FormatSelection.Pick(reportRenderers, settings.Format);
        renderer.Render(created, settings.ReportOptions);
        return ExitCodes.Success;
    }
}
