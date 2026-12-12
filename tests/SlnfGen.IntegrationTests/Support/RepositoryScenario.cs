namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// One repository run: the pinned fixture, a workspace that holds its configuration and filters, and the commands that run the
/// CLI against it. The workspace is removed when the scenario is disposed.
/// </summary>
internal sealed class RepositoryScenario(string name, FixturePin pin, string solutionPath) : IDisposable
{
    private const string ConfigFileName = "slnfgen.json";
    private const string FilterFolderName = "filters";

    private readonly TempWorkspace workspace = new();

    /// <summary>
    /// Gets the name of the fixture, such as sdk.
    /// </summary>
    public string Name => name;

    /// <summary>
    /// Gets the pin of the fixture, which holds the expected numbers.
    /// </summary>
    public FixturePin Pin => pin;

    /// <summary>
    /// Gets the full path of the solution inside the fixture checkout.
    /// </summary>
    public string SolutionPath => solutionPath;

    /// <summary>
    /// Gets the full path of the configuration file that the scenario wrote.
    /// </summary>
    public string ConfigPath => Path.Combine(workspace.FullPath, ConfigFileName);

    /// <summary>
    /// Gets the folder that the configuration writes the filter files into.
    /// </summary>
    public FilterFolder Filters => new(Path.Combine(workspace.FullPath, FilterFolderName));

    /// <summary>
    /// Opens a scenario for a fixture: checks the checkout, and writes the standard configuration into a new workspace.
    /// </summary>
    /// <param name="fixtureName">The name of the fixture, such as sdk.</param>
    /// <param name="followImports">The followImports value to write, or null to leave the switch out and take the default.</param>
    /// <returns>The scenario, or a skipped test when the checkout is missing on a developer machine.</returns>
    public static RepositoryScenario Open(string fixtureName, bool? followImports = null)
    {
        FixturePin pin = FixtureCatalog.Get(fixtureName);
        string solutionPath = FixtureLocator.RequireSolution(fixtureName, pin);
        RepositoryScenario scenario = new(fixtureName, pin, solutionPath);
        scenario.WriteStandardConfig(followImports);
        return scenario;
    }

    /// <summary>
    /// Runs generate with JSON output and no animation, with any extra options placed before the output options.
    /// </summary>
    /// <param name="extraOptions">Options such as --parallel 4.</param>
    /// <returns>The result of the run.</returns>
    public CliRun GenerateJson(params string[] extraOptions)
    {
        List<string> arguments = ["generate", ConfigPath, .. extraOptions, "--format", "json", "--no-animation"];
        return CliRunner.Run(arguments);
    }

    /// <summary>
    /// Runs the CLI with the given arguments, placing the configuration path after the command.
    /// </summary>
    /// <param name="command">The command, such as doctor.</param>
    /// <param name="options">The options that follow the configuration path.</param>
    /// <returns>The result of the run.</returns>
    public CliRun RunWithConfig(string command, params string[] options)
    {
        List<string> arguments = [command, ConfigPath, .. options];
        return CliRunner.Run(arguments);
    }

    /// <summary>
    /// Runs generate with JSON output and parses the report that it prints.
    /// </summary>
    /// <returns>The generate report.</returns>
    public GenerateReport ReadGenerateReport()
    {
        return JsonReport.Read<GenerateReport>(GenerateJson().StandardOutput);
    }

    /// <summary>
    /// Removes the workspace, and with it the configuration and every filter the scenario wrote.
    /// </summary>
    public void Dispose()
    {
        workspace.Dispose();
    }

    private void WriteStandardConfig(bool? followImports)
    {
        string solutionFromConfig = Path.GetRelativePath(workspace.FullPath, solutionPath).Replace('\\', '/');
        IReadOnlyDictionary<string, string>? properties =
            pin.Properties.Count == 0 ? null : ConfigPropertyPaths.Of(pin, solutionPath, workspace.FullPath);
        ConfigFile config = new(solutionFromConfig, properties, StandardFilters.For(pin), followImports);
        config.WriteTo(ConfigPath);
    }

}
