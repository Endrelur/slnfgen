using Shouldly;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using SlnfGen.Infrastructure.Tests.Support;
using System.Text.Json;
using System.Xml;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.ErrorMapping;

/// <summary>
/// Checks that the boundary turns the listed exception types into failures that name the file, and lets every other
/// exception through, so that a programming error is not reported as a user error.
/// </summary>
public sealed class BoundaryGuardTests
{
    private static readonly BoundaryFailure Failure = new(ErrorCode.ConfigNotFound, "C:/work/slnfgen.json", "Config file");

    [Fact]
    public void Run_OperationSucceeds_ReturnsItsValue()
    {
        string value = ResultAssertions.ValueOf(BoundaryGuard.Run(Failure, () => "value"));

        value.ShouldBe("value");
    }

    [Fact]
    public void Run_IOException_ReturnsFailureWithCodePathAndDescription()
    {
        Error error = ResultAssertions.ErrorOf(BoundaryGuard.Run<string>(Failure, () => throw new IOException("disk gone")));

        error.Code.ShouldBe(ErrorCode.ConfigNotFound);
        error.Path.ShouldBe("C:/work/slnfgen.json");
        error.Message.ShouldBe("Config file 'C:/work/slnfgen.json' could not be accessed: disk gone");
    }

    [Fact]
    public void Run_NullResult_ReturnsFailureWithTheSameCode()
    {
        Error error = ResultAssertions.ErrorOf(BoundaryGuard.Run<string>(Failure, () => null));

        error.Code.ShouldBe(ErrorCode.ConfigNotFound);
        error.Message.ShouldBe("Config file 'C:/work/slnfgen.json' does not contain any data.");
    }

    [Fact]
    public void Run_UnlistedException_PropagatesSoABugIsNotReportedAsAUserError()
    {
        Should.Throw<InvalidOperationException>(() => BoundaryGuard.Run<string>(Failure, () => throw new InvalidOperationException("bug")));
    }

    [Fact]
    public void RunAction_IOException_ReturnsFailure()
    {
        Error error = ResultAssertions.ErrorOf(BoundaryGuard.RunAction(Failure, () => throw new IOException("locked")));

        error.Message.ShouldBe("Config file 'C:/work/slnfgen.json' could not be accessed: locked");
    }

    [Fact]
    public void RunAction_Succeeds_ReturnsSuccess()
    {
        bool ran = false;

        ResultAssertions.ShouldSucceed(BoundaryGuard.RunAction(Failure, () => ran = true));

        ran.ShouldBeTrue();
    }

    [Fact]
    public void Run_XmlException_ReturnsFailureThatNamesTheXmlProblem()
    {
        Error error = ResultAssertions.ErrorOf(BoundaryGuard.Run<string>(Failure, () => throw new XmlException("unexpected end of file")));

        error.Code.ShouldBe(ErrorCode.ConfigNotFound);
        error.Message.ShouldBe("Config file 'C:/work/slnfgen.json' is not valid XML: unexpected end of file");
    }

    [Fact]
    public void Run_JsonException_ReturnsFailureThatNamesTheFormatProblem()
    {
        Error error = ResultAssertions.ErrorOf(BoundaryGuard.Run<string>(Failure, () => throw new JsonException("bad token")));

        error.Code.ShouldBe(ErrorCode.ConfigNotFound);
        error.Message.ShouldBe("Config file 'C:/work/slnfgen.json' does not match the expected format: bad token");
    }

    [Fact]
    public void Run_JsonExceptionOnAMember_NamesTheJsonPathAndTheUnknownProperty()
    {
        var exception = new JsonException(
            message: "The JSON property 'colour' could not be mapped to any .NET member contained in type 'ConfigFilterDocument'.",
            path: "$.filters[1].colour",
            lineNumber: 3,
            bytePositionInLine: 9);

        Error error = ResultAssertions.ErrorOf(BoundaryGuard.Run<string>(Failure, () => throw exception));

        error.Message.ShouldBe(
            "Config file 'C:/work/slnfgen.json' does not match the expected format at $.filters[1].colour: "
            + "the property 'colour' is not part of the format.");
    }

    [Fact]
    public void Run_JsonExceptionAtTheRoot_KeepsTheLibraryMessageWithItsPosition()
    {
        var exception = new JsonException(
            message: "The input does not contain any JSON tokens. Path: $ | LineNumber: 0 | BytePositionInLine: 0.",
            path: "$",
            lineNumber: 0,
            bytePositionInLine: 0);

        Error error = ResultAssertions.ErrorOf(BoundaryGuard.Run<string>(Failure, () => throw exception));

        error.Message.ShouldBe(
            "Config file 'C:/work/slnfgen.json' does not match the expected format: "
            + "The input does not contain any JSON tokens. Path: $ | LineNumber: 0 | BytePositionInLine: 0.");
    }
}
