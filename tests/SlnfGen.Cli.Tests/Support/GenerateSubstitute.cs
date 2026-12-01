using NSubstitute;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Results;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Stands in for the generate use case, so that a test sets what it returns and reads the request a command built.
/// </summary>
internal sealed class GenerateSubstitute
{
    /// <summary>
    /// Creates the substitute, which returns an empty successful report until a test says otherwise.
    /// </summary>
    public GenerateSubstitute()
    {
        Instance = Substitute.For<IGenerateFiltersUseCase>();
        Returns(Result.Success(ReportFixtures.EmptyGeneration()));
    }

    /// <summary>
    /// Gets the substitute that the container registers.
    /// </summary>
    public IGenerateFiltersUseCase Instance
    {
        get;
    }

    /// <summary>
    /// Makes the use case return the result for every call.
    /// </summary>
    /// <param name="result">The result to return.</param>
    public void Returns(Result<GenerationReport> result)
    {
        Instance.Execute(Arg.Any<GenerateRequest>(), Arg.Any<CancellationToken>()).Returns(result);
    }

    /// <summary>
    /// Makes the use case throw for every call, which simulates a defect that no result describes.
    /// </summary>
    /// <param name="exception">The exception to throw.</param>
    public void Throws(Exception exception)
    {
        Instance.Execute(Arg.Any<GenerateRequest>(), Arg.Any<CancellationToken>())
            .Returns<Result<GenerationReport>>(_ => throw exception);
    }

    /// <summary>
    /// Gets the request of the one call the use case received.
    /// </summary>
    /// <returns>The request.</returns>
    public GenerateRequest ReceivedRequest()
    {
        Instance.Received(1).Execute(Arg.Any<GenerateRequest>(), Arg.Any<CancellationToken>());
        return (GenerateRequest)Instance.ReceivedCalls().Single().GetArguments()[0]!;
    }

    /// <summary>
    /// Asserts that the use case was not called, which is how a rejected command line is checked.
    /// </summary>
    public void AssertNotCalled()
    {
        Instance.DidNotReceiveWithAnyArgs().Execute(default!, default);
    }
}
