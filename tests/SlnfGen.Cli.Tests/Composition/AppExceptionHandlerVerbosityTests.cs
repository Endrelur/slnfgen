using Shouldly;
using SlnfGen.Cli.Composition;
using SlnfGen.Cli.Tests.Support;
using Xunit;

namespace SlnfGen.Cli.Tests.Composition;

/// <summary>
/// Checks that an exception no command handled shows its type and stack only when the user asked for verbose output.
/// </summary>
public sealed class AppExceptionHandlerVerbosityTests
{
    [Fact]
    public void Generate_UnexpectedExceptionWithVerbose_ShowsTheExceptionType()
    {
        var host = CliTestHost.WithSubstitutes();
        host.UseCases.Generate.Throws(new InvalidOperationException("the disk vanished"));

        CliRunResult result = host.Run("generate", "--verbose");

        result.ExitCode.ShouldBe(ExitCodes.InternalError);
        result.Output.ShouldContain("Unexpected internal error: the disk vanished");
        result.Output.ShouldContain("InvalidOperationException");
    }

    [Fact]
    public void Generate_UnexpectedExceptionWithJson_WritesOneJsonErrorDocument()
    {
        // Security review F12: with --format json, an internal error printed a text line, so a CI step that parses the output
        // failed to parse instead of reading the code.
        var host = CliTestHost.WithSubstitutes();
        host.UseCases.Generate.Throws(new InvalidOperationException("the disk vanished"));

        CliRunResult result = host.Run("generate", "--format", "json");

        result.ExitCode.ShouldBe(ExitCodes.InternalError);
        result.Output.ShouldNotContain("Unexpected internal error");
        using var document = System.Text.Json.JsonDocument.Parse(host.RawOutput.Text);
        System.Text.Json.JsonElement error = document.RootElement.GetProperty("error");
        error.GetProperty("code").GetString().ShouldBe("unexpected");
        error.GetProperty("message").GetString()!.ShouldContain("the disk vanished");
    }

    [Fact]
    public void Generate_UnexpectedExceptionWithoutVerbose_HidesTheExceptionType()
    {
        var host = CliTestHost.WithSubstitutes();
        host.UseCases.Generate.Throws(new InvalidOperationException("the disk vanished"));

        CliRunResult result = host.Run("generate");

        result.ExitCode.ShouldBe(ExitCodes.InternalError);
        result.Output.ShouldContain("Unexpected internal error: the disk vanished");
        result.Output.ShouldNotContain("InvalidOperationException");
    }
}
