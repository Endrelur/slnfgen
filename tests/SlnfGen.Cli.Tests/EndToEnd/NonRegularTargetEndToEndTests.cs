using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using System.Diagnostics;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Checks that a filter path taken by a named pipe or a folder fails generate with the output error (exit 5) in every mode,
/// and that the pipe is left as it was. Generate never reads such a path and never replaces it.
/// </summary>
public sealed class NonRegularTargetEndToEndTests : IDisposable
{
    private const int OutputError = 5;

    private readonly TempDirectory folder = new();

    /// <summary>
    /// Removes the folder that the test used.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Theory]
    [InlineData("")]
    [InlineData("--dry-run")]
    [InlineData("--diff")]
    [InlineData("--check")]
    public async Task Generate_TargetIsANamedPipe_ExitsWithOutputErrorAndLeavesThePipe(string mode)
    {
        if (!OperatingSystem.IsLinux())
        {
            Assert.Skip("Named pipes are created with mkfifo, which is available on Linux.");
            return;
        }

        string configPath = WriteConfig();
        string pipePath = Path.Combine(folder.FullPath, "out", "app.slnf");
        NamedPipes.Create(pipePath);

        CliRunResult result = await RunGenerate(configPath, mode);

        result.ExitCode.ShouldBe(OutputError);
        IsNamedPipe(pipePath).ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("--dry-run")]
    [InlineData("--check")]
    public async Task Generate_TargetIsAFolder_ExitsWithOutputError(string mode)
    {
        string configPath = WriteConfig();
        Directory.CreateDirectory(Path.Combine(folder.FullPath, "out", "app.slnf"));

        CliRunResult result = await RunGenerate(configPath, mode);

        result.ExitCode.ShouldBe(OutputError);
        Directory.Exists(Path.Combine(folder.FullPath, "out", "app.slnf")).ShouldBeTrue();
    }

    private static Task<CliRunResult> RunGenerate(string configPath, string mode)
    {
        string[] args = string.IsNullOrEmpty(mode)
            ? ["generate", configPath]
            : ["generate", configPath, mode];

        // A generate that waits for a writer on a pipe never finishes, so the wait ends with a timeout and fails the test.
        Task<CliRunResult> run = Task.Run(() => CliTestHost.WithRealUseCases().Run(args), TestContext.Current.CancellationToken);
        return run.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    private string WriteConfig()
    {
        folder.WriteText("App.slnx", "<Solution>\n  <Project Path=\"App/App.csproj\" />\n</Solution>\n");
        folder.WriteText("App/App.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />\n");
        Directory.CreateDirectory(Path.Combine(folder.FullPath, "out"));
        return folder.WriteText(
            "slnfgen.json",
            "{ \"solution\": \"App.slnx\", \"filters\": [ { \"name\": \"app\", \"output\": { \"directory\": \"out\" } } ] }");
    }

    private static bool IsNamedPipe(string path)
    {
        ProcessStartInfo startInfo = new("test")
        {
            UseShellExecute = false,
        };
        startInfo.ArgumentList.Add("-p");
        startInfo.ArgumentList.Add(path);
        using Process process = Process.Start(startInfo) ?? throw new InvalidOperationException("test did not start.");
        process.WaitForExit();
        return process.ExitCode == 0;
    }
}
