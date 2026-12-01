using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks that generate refuses a configuration path that is a named pipe with the configuration exit code, and does not
/// wait for a writer that never comes.
/// </summary>
public sealed class InputFileGuardEndToEndTests : IDisposable
{
    private const int ConfigError = 2;

    private readonly TempDirectory folder = new();

    /// <summary>
    /// Removes the folder that the test used.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Fact]
    public async Task Generate_WithAConfigThatIsANamedPipe_ExitsWithConfigErrorWithoutWaitingForAWriter()
    {
        if (!OperatingSystem.IsLinux())
        {
            Assert.Skip("Named pipes are created with mkfifo, which is available on Linux.");
            return;
        }

        string pipePath = Path.Combine(folder.FullPath, "pipe-config.json");
        NamedPipes.Create(pipePath);

        Task<CliRunResult> run = Task.Run(
            () => CliTestHost.WithRealUseCases().Run("generate", pipePath),
            TestContext.Current.CancellationToken);

        // A generate that waits for a writer never finishes, so the wait ends with a timeout and fails the test.
        CliRunResult result = await run.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        result.ExitCode.ShouldBe(ConfigError);
    }
}
