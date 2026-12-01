using NSubstitute;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Builds the configuration and request values that generate tests share, so that every test starts from the same
/// paths and differs only where it says so.
/// </summary>
internal static class TestConfig
{
    public const string ConfigDirectory = "/repo/config";
    public const string ConfigPath = "/repo/config/slnfgen.json";
    public const string DefaultSolutionPath = "../src/App.slnx";

    /// <summary>
    /// Makes a configuration loader return a configuration with the given filters.
    /// </summary>
    /// <param name="configLoader">The loader substitute.</param>
    /// <param name="filters">The filters, in configuration order.</param>
    public static void Use(IConfigLoader configLoader, params FilterSpec[] filters)
    {
        configLoader.Load(Arg.Any<string>()).Returns(Result.Success(With(filters)));
    }

    /// <summary>
    /// Makes a configuration loader fail.
    /// </summary>
    /// <param name="configLoader">The loader substitute.</param>
    /// <param name="error">The failure the loader returns.</param>
    public static void Fail(IConfigLoader configLoader, Error error)
    {
        configLoader.Load(Arg.Any<string>()).Returns(Result.Failure<SlnfGenConfig>(error));
    }

    /// <summary>
    /// Builds a configuration that lives in the test configuration directory.
    /// </summary>
    /// <param name="filters">The filters, in configuration order.</param>
    /// <returns>The configuration.</returns>
    public static SlnfGenConfig With(params FilterSpec[] filters)
    {
        return new SlnfGenConfig(
            ConfigDirectory: ConfigDirectory,
            Solution: DefaultSolutionPath,
            Properties: new Dictionary<string, string>(StringComparer.Ordinal),
            Filters: filters);
    }

    /// <summary>
    /// Builds a generate request that points at the test configuration file.
    /// </summary>
    /// <param name="dryRun">True to request a dry run.</param>
    /// <param name="showDiff">True to request the diff in the report.</param>
    /// <param name="checkOnly">True to request a check without writing.</param>
    /// <param name="parallelism">The number of project reading workers.</param>
    /// <returns>The request.</returns>
    public static GenerateRequest Request(
        bool dryRun = false,
        bool showDiff = false,
        bool checkOnly = false,
        int parallelism = 1)
    {
        return new GenerateRequest(
            ConfigPath: ConfigPath,
            DryRun: dryRun,
            ShowDiff: showDiff,
            CheckOnly: checkOnly,
            Parallelism: parallelism);
    }
}
