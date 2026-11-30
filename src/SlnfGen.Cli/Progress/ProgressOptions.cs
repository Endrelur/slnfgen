namespace SlnfGen.Cli.Progress;

/// <summary>
/// The options that decide how progress is shown for one run, copied from the command line so that the progress code does not
/// depend on the command settings.
/// </summary>
/// <param name="NoAnimationFlag">True when the user passed --no-animation.</param>
/// <param name="JsonOutput">True when the output format is JSON.</param>
/// <param name="Quiet">True when the user passed --quiet.</param>
/// <param name="Verbose">True when the user passed --verbose, which makes plain progress lines appear.</param>
internal sealed record ProgressOptions(bool NoAnimationFlag, bool JsonOutput, bool Quiet, bool Verbose);
