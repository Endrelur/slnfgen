using Shouldly;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.ErrorMapping;

/// <summary>
/// Checks that a failure message shows a long path shortened, while the error keeps the whole path for the caller.
/// </summary>
public sealed class BoundaryFailureEchoTests
{
    [Fact]
    public void Fail_LongPath_MessageShowsNoMoreThanTheEchoLimitAndTheErrorKeepsThePath()
    {
        string longPath = new('d', 5000);
        BoundaryFailure failure = new(ErrorCode.ConfigInvalid, longPath, "Config file");

        Error error = ResultAssertions.ErrorOf(failure.Fail<int>("is not valid"));

        error.Message.ShouldNotContain(longPath);
        error.Message.ShouldContain("...");
        error.Path.ShouldBe(longPath);
    }
}
