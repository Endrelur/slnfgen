using NSubstitute;
using SlnfGen.Contracts.Init;
using SlnfGen.Domain.Results;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Stands in for the init use case, so that a test sets what it returns and reads the request a command built.
/// </summary>
internal sealed class InitSubstitute
{
    /// <summary>
    /// Creates the substitute, which returns a successful result for a default configuration until a test says otherwise.
    /// </summary>
    public InitSubstitute()
    {
        Instance = Substitute.For<IInitConfigUseCase>();
        Returns(Result.Success(new InitResult(ConfigPath: "/work/slnfgen.json", SolutionPath: "/work/App.slnx")));
    }

    /// <summary>
    /// Gets the substitute that the container registers.
    /// </summary>
    public IInitConfigUseCase Instance
    {
        get;
    }

    /// <summary>
    /// Makes the use case return the result for every call.
    /// </summary>
    /// <param name="result">The result to return.</param>
    public void Returns(Result<InitResult> result)
    {
        Instance.Execute(Arg.Any<InitRequest>()).Returns(result);
    }

    /// <summary>
    /// Gets the request of the one call the use case received.
    /// </summary>
    /// <returns>The request.</returns>
    public InitRequest ReceivedRequest()
    {
        Instance.Received(1).Execute(Arg.Any<InitRequest>());
        return (InitRequest)Instance.ReceivedCalls().Single().GetArguments()[0]!;
    }
}
