using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Results;

using Xunit;

namespace SlnfGen.Cli.Tests.Commands.Generate;

/// <summary>
/// Checks that a generate run that is cancelled, or whose use case throws, ends with the exit code and message that the
/// specification gives.
/// </summary>
public sealed class GenerateInterruptionTests
{
    [Fact]
    public async Task Generate_WhenTheRunIsCancelled_ExitsWith130WithoutPrintingAnError()
    {
        var host = CliTestHost.WithSubstitutes();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        host.UseCases.Generate.Returns(Result.Failure<GenerationReport>(new Error(ErrorCode.Unexpected, "Cancelled", Path: null)));

        CliRunResult result = await host.RunAsync(cancellation.Token, "generate");

        result.ExitCode.ShouldBe(130);
        result.Output.ShouldNotContain("Cancelled");
    }

    [Fact]
    public void Generate_WhenTheUseCaseThrows_ExitsWith70AndNamesTheMessage()
    {
        var host = CliTestHost.WithSubstitutes();
        host.UseCases.Generate.Throws(new InvalidOperationException("the disk vanished"));

        CliRunResult result = host.Run("generate");

        result.ExitCode.ShouldBe(70);
        result.Output.ShouldContain("Unexpected internal error: the disk vanished");
        result.Output.ShouldNotContain("at SlnfGen");
    }
}
