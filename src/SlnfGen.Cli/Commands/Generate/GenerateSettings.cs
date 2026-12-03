using SlnfGen.Cli.Commands.Shared;
using SlnfGen.Cli.Rendering;
using SlnfGen.Contracts.Generate;
using Spectre.Console;
using Spectre.Console.Cli;
using System.ComponentModel;
using System.Globalization;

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
    [Description("Exit with code 1 when a filter differs from disk. Implies --diff and never writes a file.")]
    public bool Check
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets the parallel flag as the user wrote it: null when given without a number, the text otherwise. Absent, the
    /// flag is not set. The text is parsed here so that a non-number gets a message of our own.
    /// </summary>
    [CommandOption("--parallel [N]")]
    [Description("Read project files with N workers. 0 or no number = processor count. Absent = one thread.")]
    public FlagValue<string> Parallel
    {
        get;
        set;
    } = new();

    private WorkerCountReading? parsedWorkerCount;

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
            DryRun: DryRun,
            ShowDiff: ShowsDiff,
            CheckOnly: Check,
            Parallelism: ResolveParallelism(processorCount),
            CollectEvidence: Format == OutputFormat.Json);
    }

    /// <summary>
    /// Checks the parallel flag after the common rules pass: it must be a whole number, and not a negative one.
    /// </summary>
    /// <returns>The validation result.</returns>
    public override ValidationResult Validate()
    {
        ValidationResult commonResult = base.Validate();
        if (!commonResult.Successful)
        {
            return commonResult;
        }

        return ValidateWorkerCount();
    }

    private bool ShowsDiff => Diff || Check;

    private ValidationResult ValidateWorkerCount()
    {
        if (!Parallel.IsSet || string.IsNullOrEmpty(Parallel.Value))
        {
            return ValidationResult.Success();
        }

        WorkerCountReading reading = ReadWorkerCount();
        if (!reading.IsWholeNumber)
        {
            return ValidationResult.Error("--parallel expects a whole number, for example --parallel 4");
        }

        return reading.Workers < 0
            ? ValidationResult.Error("--parallel cannot be negative. Use 0 or no number for the processor count.")
            : ValidationResult.Success();
    }

    private int ResolveParallelism(int processorCount)
    {
        if (!Parallel.IsSet)
        {
            return 1;
        }

        WorkerCountReading reading = ReadWorkerCount();
        return reading.IsWholeNumber && reading.Workers > 0 ? reading.Workers : processorCount;
    }

    /// <summary>
    /// Reads the number after --parallel. The text is parsed once per run, so validation and the request agree on it.
    /// </summary>
    /// <returns>The reading of the text.</returns>
    private WorkerCountReading ReadWorkerCount()
    {
        if (parsedWorkerCount is null)
        {
            bool isWholeNumber = TryReadWorkerCount(Parallel.Value, out int workers);
            parsedWorkerCount = new WorkerCountReading(IsWholeNumber: isWholeNumber, Workers: workers);
        }

        return parsedWorkerCount;
    }

    private static bool TryReadWorkerCount(string? text, out int workers)
    {
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out workers);
    }
}
