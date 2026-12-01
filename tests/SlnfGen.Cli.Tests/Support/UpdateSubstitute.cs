using NSubstitute;
using SlnfGen.Contracts.Update;
using SlnfGen.Domain.Results;
using SlnfGen.Domain.Versions;
using SlnfGen.TestSupport;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Stands in for the update use case, so that a test sets what it returns and reads the request a command built.
/// </summary>
internal sealed class UpdateSubstitute
{
    /// <summary>
    /// Creates the substitute, which reports that the running version is up to date until a test says otherwise.
    /// </summary>
    public UpdateSubstitute()
    {
        Instance = Substitute.For<IUpdateUseCase>();
        Returns(Result.Success(new UpdateReport(
            Current: ResultAssertions.ValueOf(SemanticVersion.Parse("0.1.0")),
            Target: ResultAssertions.ValueOf(SemanticVersion.Parse("0.1.0")),
            Outcome: UpdateOutcome.UpToDate,
            ReplacedPath: null)));
    }

    /// <summary>
    /// Gets the substitute that the container registers.
    /// </summary>
    public IUpdateUseCase Instance
    {
        get;
    }

    /// <summary>
    /// Makes the use case return the result for every call.
    /// </summary>
    /// <param name="result">The result to return.</param>
    public void Returns(Result<UpdateReport> result)
    {
        Instance.Execute(Arg.Any<UpdateRequest>(), Arg.Any<CancellationToken>()).Returns(result);
    }

    /// <summary>
    /// Gets the request of the one call the use case received.
    /// </summary>
    /// <returns>The request.</returns>
    public UpdateRequest ReceivedRequest()
    {
        Instance.Received(1).Execute(Arg.Any<UpdateRequest>(), Arg.Any<CancellationToken>());
        return (UpdateRequest)Instance.ReceivedCalls().Single().GetArguments()[0]!;
    }

    /// <summary>
    /// Asserts that the use case was not called, which is how a rejected command line is checked.
    /// </summary>
    public void AssertNotCalled()
    {
        Instance.DidNotReceiveWithAnyArgs().Execute(default!, default);
    }
}
