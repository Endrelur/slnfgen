using SlnfGen.Cli.Progress;
using SlnfGen.Cli.Rendering;
using Spectre.Console;
using Spectre.Console.Cli;
using System.ComponentModel;

namespace SlnfGen.Cli.Commands.Shared;

/// <summary>
/// The options that every command which prints a report shares: the output format, animation, and verbosity.
/// </summary>
internal abstract class CommonCommandSettings : CommandSettings
{
    /// <summary>
    /// Gets or sets the output format.
    /// </summary>
    [CommandOption("--format <FORMAT>")]
    [Description("The output format: text for people, json for scripts.")]
    public OutputFormat Format
    {
        get;
        set;
    } = OutputFormat.Text;

    /// <summary>
    /// Gets or sets a value that is true when the user asked for plain output without spinners or progress bars.
    /// </summary>
    [CommandOption("--no-animation")]
    [Description("Print plain lines without spinners or progress bars.")]
    public bool NoAnimation
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets a value that is true when the user asked for more detail.
    /// </summary>
    [CommandOption("-v|--verbose")]
    [Description("Show more detail: timings, informational findings and progress lines.")]
    public bool Verbose
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets a value that is true when the user asked for only what needs action.
    /// </summary>
    [CommandOption("-q|--quiet")]
    [Description("Show only warnings, errors and the line that decides the exit code.")]
    public bool Quiet
    {
        get;
        set;
    }

    /// <summary>
    /// Gets the options that decide how progress is shown for this run.
    /// </summary>
    public ProgressOptions ProgressOptions => new(
        NoAnimationFlag: NoAnimation,
        JsonOutput: Format == OutputFormat.Json,
        Quiet: Quiet,
        Verbose: Verbose);

    /// <summary>
    /// Gets the options that decide what a report shows. Commands without a diff or a check show neither.
    /// </summary>
    public virtual RenderOptions ReportOptions => new(Verbose: Verbose, Quiet: Quiet, ShowDiff: false, CheckOnly: false);

    /// <summary>
    /// Rejects verbose and quiet together, because they ask for opposite amounts of output.
    /// </summary>
    /// <returns>The validation result.</returns>
    public override ValidationResult Validate()
    {
        if (Verbose && Quiet)
        {
            return ValidationResult.Error("--verbose and --quiet cannot be used together. Choose one.");
        }

        return ValidationResult.Success();
    }
}
