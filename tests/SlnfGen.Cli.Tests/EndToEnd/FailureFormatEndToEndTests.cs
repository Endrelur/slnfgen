using Shouldly;
using SlnfGen.Cli.Composition;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.TestSupport;
using System.Text.Json;
using Xunit;

namespace SlnfGen.Cli.Tests.EndToEnd;

/// <summary>
/// Runs a command against a configuration file that does not exist, and checks that the failure is written in the format
/// the user asked for: one JSON error document on standard output, or the text error on the console.
/// </summary>
public sealed class FailureFormatEndToEndTests : IDisposable
{
    private readonly TempDirectory folder = new();

    /// <summary>
    /// Removes the folder.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Fact]
    public void Generate_MissingConfigWithJson_WritesOneErrorDocumentAndNoText()
    {
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", MissingConfigPath, "--format", "json");

        result.ExitCode.ShouldBe(ExitCodes.ConfigError);
        using var document = JsonDocument.Parse(host.RawOutput.Text);
        JsonElement error = document.RootElement.GetProperty("error");
        error.GetProperty("code").GetString().ShouldBe("confignotfound");
        error.GetProperty("path").GetString().ShouldBe(MissingConfigPath);
        result.Output.ShouldBeEmpty();
    }

    [Fact]
    public void Generate_MissingConfigInText_WritesTheTextErrorAndNoJson()
    {
        var host = CliTestHost.WithRealUseCases();

        CliRunResult result = host.Run("generate", MissingConfigPath);

        result.ExitCode.ShouldBe(ExitCodes.ConfigError);
        result.Output.ShouldContain("Error:");
        result.Output.ShouldContain(MissingConfigPath);
        host.RawOutput.Text.ShouldBeEmpty();
    }

    private string MissingConfigPath => Path.Combine(folder.FullPath, "missing.json");
}
