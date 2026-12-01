using SlnfGen.TestSupport;

namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// Finds the built CLI assembly and runs it with the same host that runs the tests, so that the CLI and the tests use one runtime.
/// The assembly is found in the build output of the CLI project for the configuration that built the tests.
/// </summary>
internal static class CliRunner
{
    private const string CliProjectFolder = "SlnfGen.Cli";
    private const string CliAssemblyName = "slnfgen.dll";
    private const string CliOverrideVariable = "SLNFGEN_CLI_DLL";

    /// <summary>
    /// Gets the full path of the built CLI assembly. The environment variable SLNFGEN_CLI_DLL replaces the search.
    /// </summary>
    public static string CliAssemblyPath
    {
        get
        {
            string? overridePath = Environment.GetEnvironmentVariable(CliOverrideVariable);
            if (!string.IsNullOrWhiteSpace(overridePath))
            {
                return overridePath;
            }

            string buildFolder = Path.Combine(
                RepositoryFiles.Root,
                "src",
                CliProjectFolder,
                "bin",
                BuildConfiguration,
                TargetFramework);
            return Path.Combine(buildFolder, CliAssemblyName);
        }
    }

    /// <summary>
    /// Runs the CLI with the given arguments, failing with the expected location when the assembly is not built.
    /// </summary>
    /// <param name="arguments">The CLI command and its options, passed one by one.</param>
    /// <returns>The result of the run.</returns>
    public static CliRun Run(IReadOnlyList<string> arguments)
    {
        string assemblyPath = CliAssemblyPath;
        if (!File.Exists(assemblyPath))
        {
            string message = $"The CLI assembly was not found at '{assemblyPath}'. "
                + $"Build src/SlnfGen.Cli first, or set {CliOverrideVariable}.";
            throw new FileNotFoundException(message, assemblyPath);
        }

        List<string> fullArguments = [assemblyPath, .. arguments];
        return ProcessRunner.Run(DotnetSdk.HostPath, fullArguments);
    }

    private static string TargetFramework =>
        Path.GetFileName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory));

    private static string BuildConfiguration
    {
        get
        {
            string trimmed = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
            return Path.GetFileName(Path.GetDirectoryName(trimmed) ?? string.Empty);
        }
    }
}
