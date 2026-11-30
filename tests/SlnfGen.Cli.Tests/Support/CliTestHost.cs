using Microsoft.Extensions.DependencyInjection;
using SlnfGen.Cli.Composition;
using Spectre.Console.Cli;
using Spectre.Console.Testing;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Runs the command application the way the program does, with a test console and recorded raw output. By default the use
/// cases are substituted, so that a test controls exactly what a command receives and returns. A host runs the application
/// once, as one process does, so a test that runs several commands creates a host for each run.
/// </summary>
internal sealed class CliTestHost
{
    private readonly CommandApp app;
    private readonly SettingsRecorder recorder = new();

    private CliTestHost(bool useRealUseCases)
    {
        var services = new ServiceCollection();
        UseCases = new UseCaseSubstitutes();
        RawOutput = new RawOutputCapture();
        Environment = new FakeCliEnvironment();
        HostServices.Populate(services, useRealUseCases, UseCases);
        HostServices.Register(services, ConsoleProfile.Prepare(Console), RawOutput, Environment);
        app = TestApplicationFactory.Create(services, Console, recorder);
    }

    /// <summary>
    /// Gets the console that commands print to, which tests configure before a run (for example its width).
    /// </summary>
    public TestConsole Console
    {
        get;
    } = new();

    /// <summary>
    /// Gets the raw output that JSON and schema commands write to.
    /// </summary>
    public RawOutputCapture RawOutput
    {
        get;
    }

    /// <summary>
    /// Gets the environment facts that commands read.
    /// </summary>
    public FakeCliEnvironment Environment
    {
        get;
    }

    /// <summary>
    /// Gets the use case substitutes, which tests use to set the results that the use cases return and to read the requests.
    /// </summary>
    public UseCaseSubstitutes UseCases
    {
        get;
    }

    /// <summary>
    /// Creates a host whose use cases are substitutes.
    /// </summary>
    /// <returns>The host.</returns>
    public static CliTestHost WithSubstitutes()
    {
        return new CliTestHost(useRealUseCases: false);
    }

    /// <summary>
    /// Creates a host that uses the real application and infrastructure, so that a test exercises the whole program.
    /// </summary>
    /// <returns>The host.</returns>
    public static CliTestHost WithRealUseCases()
    {
        return new CliTestHost(useRealUseCases: true);
    }

    /// <summary>
    /// Runs the application with the arguments.
    /// </summary>
    /// <param name="args">The command line arguments.</param>
    /// <returns>The exit code, the console output and the parsed settings.</returns>
    public CliRunResult Run(params string[] args)
    {
        int exitCode = app.Run(args);
        return new CliRunResult(exitCode, Console.Output, recorder.Settings);
    }

    /// <summary>
    /// Runs the application with a cancellation token, so that a test can cancel the run.
    /// </summary>
    /// <param name="cancellationToken">The token that stops the run.</param>
    /// <param name="args">The command line arguments.</param>
    /// <returns>The exit code, the console output and the parsed settings.</returns>
    public async Task<CliRunResult> RunAsync(CancellationToken cancellationToken, params string[] args)
    {
        int exitCode = await app.RunAsync(args, cancellationToken).ConfigureAwait(false);
        return new CliRunResult(exitCode, Console.Output, recorder.Settings);
    }
}
