using SlnfGen.Cli.Commands.Shared;
using SlnfGen.Cli.Rendering;
using SlnfGen.Contracts.Generate;
using Spectre.Console;
using Spectre.Console.Cli;
using System.ComponentModel;

namespace SlnfGen.Cli.Commands.Generate;

/// <summary>
/// The options of the generate command, with the rules that combine them and the request they produce.
/// </summary>
internal sealed class GenerateSettings : CommonCommandSettings
{
    /// <summary>
    /// Gets or sets the configuration file to generate from, or null for the default.
    /// </summary>
    [CommandArgument(0, "[config]")]
    [Description("The configuration file. Defaults to slnfgen.json in the current directory.")]
    public string? ConfigPath
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets a value that is true when the user asked for a preview that writes no file.
    /// </summary>
    [CommandOption("--dry-run")]
    [Description("Show what would be written, without writing any file.")]
    public bool DryRun
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets a value that is true when the user asked to see the projects each filter adds and removes.
    /// </summary>
    [CommandOption("--diff")]
    [Description("Show the projects that each filter adds and removes compared with the file on disk.")]
    public bool Diff
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets a value that is true when the user asked to fail when any filter differs from disk.
    /// </summary>
    [CommandOption("--check")]
    [Description("Exit with code 1 when a filter differs from disk. Implies --dry-run and --diff.")]
    public bool Check
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets the parallel flag. Given without a number, it means the processor count. Absent, it means one thread.
    /// </summary>
    [CommandOption("--parallel [N]")]
    [Description("Read project files with N workers. Without N, use the processor count. Absent, read on one thread.")]
    public FlagValue<int> Parallel
    {
        get;
        set;
    } = new();

    /// <summary>
    /// Gets the options of the report: the diff is shown when asked for or implied by the check.
    /// </summary>
    public override RenderOptions ReportOptions => new(Verbose: Verbose, Quiet: Quiet, ShowDiff: ShowsDiff, CheckOnly: Check);

    /// <summary>
    /// Builds the request that the use case receives from these options.
    /// </summary>
    /// <param name="processorCount">The number of processors, which the parallel flag uses when it has no number.</param>
    /// <returns>The request.</returns>
    public GenerateRequest ToRequest(int processorCount)
    {
        return new GenerateRequest(
            ConfigPath: ConfigPath ?? DefaultNames.ConfigFileName,
            DryRun: DryRun || Check,
            ShowDiff: ShowsDiff,
            CheckOnly: Check,
            Parallelism: ResolveParallelism(processorCount));
    }

    /// <summary>
    /// Rejects a parallel worker count below zero, after the common rules pass.
    /// </summary>
    /// <returns>The validation result.</returns>
    public override ValidationResult Validate()
    {
        ValidationResult commonResult = base.Validate();
        if (!commonResult.Successful)
        {
            return commonResult;
        }

        if (Parallel.IsSet && Parallel.Value < 0)
        {
            return ValidationResult.Error(
                "--parallel needs a worker count of 1 or more, or no count for the processor count.");
        }

        return ValidationResult.Success();
    }

    private bool ShowsDiff => Diff || Check;

    private int ResolveParallelism(int processorCount)
    {
        if (!Parallel.IsSet)
        {
            return 1;
        }

        return Parallel.Value > 0 ? Parallel.Value : processorCount;
    }
}
