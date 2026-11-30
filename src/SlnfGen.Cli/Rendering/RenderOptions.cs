namespace SlnfGen.Cli.Rendering;

/// <summary>
/// The options that decide what a report shows, copied from the command line so that renderers do not depend on the
/// command settings.
/// </summary>
/// <param name="Verbose">True to show informational findings, project changes and timings.</param>
/// <param name="Quiet">True to show only warnings, errors and the line that decides the exit code.</param>
/// <param name="ShowDiff">True to show the projects that each filter adds and removes.</param>
/// <param name="CheckOnly">True when the run only checks, so that drift is shown as the line that decides the exit code.</param>
internal sealed record RenderOptions(bool Verbose, bool Quiet, bool ShowDiff, bool CheckOnly);
