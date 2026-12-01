using NSubstitute;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Results;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Stands in for the doctor use case, so that a test sets what it returns and reads the request a command built.
/// </summary>
internal sealed class DoctorSubstitute
{
    /// <summary>
    /// Creates the substitute, which returns a report with no findings until a test says otherwise.
    /// </summary>
    public DoctorSubstitute()
    {
        Instance = Substitute.For<IDoctorUseCase>();
        Returns(Result.Success(ReportFixtures.EmptyDoctor()));
    }

    /// <summary>
    /// Gets the substitute that the container registers.
    /// </summary>
    public IDoctorUseCase Instance
    {
        get;
    }

    /// <summary>
    /// Makes the use case return the result for every call.
    /// </summary>
    /// <param name="result">The result to return.</param>
    public void Returns(Result<DoctorReport> result)
    {
        Instance.Execute(Arg.Any<DoctorRequest>(), Arg.Any<CancellationToken>()).Returns(result);
    }

    /// <summary>
    /// Gets the request of the one call the use case received.
    /// </summary>
    /// <returns>The request.</returns>
    public DoctorRequest ReceivedRequest()
    {
        Instance.Received(1).Execute(Arg.Any<DoctorRequest>(), Arg.Any<CancellationToken>());
        return (DoctorRequest)Instance.ReceivedCalls().Single().GetArguments()[0]!;
    }

    /// <summary>
    /// Asserts that the use case was not called, which is how a rejected command line is checked.
    /// </summary>
    public void AssertNotCalled()
    {
        Instance.DidNotReceiveWithAnyArgs().Execute(default!, default);
    }
}
