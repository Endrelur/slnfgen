using Shouldly;
using SlnfGen.Domain.Results;
using Xunit;

namespace SlnfGen.Domain.Tests.Results;

public sealed class ResultTests
{
    private static Error SampleError()
    {
        return new Error(Code: ErrorCode.SolutionNotFound, Message: "Solution is missing.", Path: "src/App.slnx");
    }

    [Fact]
    public void Success_WithoutValue_IsSuccessAndNotFailure()
    {
        var result = Result.Success();

        result.IsSuccess.ShouldBeTrue();
        result.IsFailure.ShouldBeFalse();
    }

    [Fact]
    public void Success_WithoutValue_TryGetErrorReturnsFalse()
    {
        var result = Result.Success();

        result.TryGetError(out _).ShouldBeFalse();
    }

    [Fact]
    public void Failure_WithError_IsFailureAndNotSuccess()
    {
        var result = Result.Failure(SampleError());

        result.IsSuccess.ShouldBeFalse();
        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Failure_WithError_TryGetErrorReturnsTheSameError()
    {
        Error expected = SampleError();
        var result = Result.Failure(expected);

        result.TryGetError(out Error actual).ShouldBeTrue();
        actual.ShouldBe(expected);
    }

    [Fact]
    public void Success_WithValue_IsSuccessAndTryGetValueReturnsIt()
    {
        var result = Result.Success("generated");

        result.IsSuccess.ShouldBeTrue();
        result.IsFailure.ShouldBeFalse();
        result.TryGetValue(out string? value).ShouldBeTrue();
        value.ShouldBe("generated");
    }

    [Fact]
    public void Success_WithValue_TryGetErrorReturnsFalse()
    {
        var result = Result.Success(42);

        result.TryGetError(out _).ShouldBeFalse();
    }

    [Fact]
    public void Success_WithDefaultValueType_IsStillSuccess()
    {
        var result = Result.Success(0);

        result.IsSuccess.ShouldBeTrue();
        result.TryGetValue(out int value).ShouldBeTrue();
        value.ShouldBe(0);
    }

    [Fact]
    public void Success_WithNullReference_BecomesUnexpectedFailure()
    {
        var result = Result.Success<string>(null!);

        result.IsFailure.ShouldBeTrue();
        result.TryGetError(out Error error).ShouldBeTrue();
        error.Code.ShouldBe(ErrorCode.Unexpected);
    }

    [Fact]
    public void FromError_GenericFailure_TryGetValueReturnsFalse()
    {
        var result = Result.Failure<int>(SampleError());

        result.TryGetValue(out int value).ShouldBeFalse();
        value.ShouldBe(0);
    }

    [Fact]
    public void Failure_WithError_KeepsCodeMessageAndPath()
    {
        var result = Result.Failure<int>(SampleError());

        result.TryGetError(out Error error).ShouldBeTrue();
        error.Code.ShouldBe(ErrorCode.SolutionNotFound);
        error.Message.ShouldBe("Solution is missing.");
        error.Path.ShouldBe("src/App.slnx");
    }

    [Fact]
    public void Error_WithoutPath_HasNullPath()
    {
        Error error = new(Code: ErrorCode.InvalidArgument, Message: "Bad input.");

        error.Path.ShouldBeNull();
    }

    [Fact]
    public void Map_OnSuccess_TransformsValue()
    {
        var result = Result.Success("abc");

        Result<int> mapped = result.Map(text => text.Length);

        mapped.TryGetValue(out int length).ShouldBeTrue();
        length.ShouldBe(3);
    }

    [Fact]
    public void Map_OnFailure_KeepsErrorAndDoesNotInvokeFunction()
    {
        var failed = Result.Failure<string>(SampleError());
        bool functionWasCalled = false;

        Result<int> mapped = failed.Map(text =>
        {
            functionWasCalled = true;
            return text.Length;
        });

        functionWasCalled.ShouldBeFalse();
        mapped.TryGetError(out Error error).ShouldBeTrue();
        error.Code.ShouldBe(ErrorCode.SolutionNotFound);
    }

    [Fact]
    public void Map_FunctionReturnsNull_BecomesUnexpectedFailure()
    {
        var result = Result.Success("value");

        Result<string> mapped = result.Map<string>(text => null!);

        mapped.TryGetError(out Error error).ShouldBeTrue();
        error.Code.ShouldBe(ErrorCode.Unexpected);
    }

    [Fact]
    public void Bind_OnSuccessWithSuccessfulInner_ReturnsInnerValue()
    {
        var result = Result.Success("abc");

        Result<int> bound = result.Bind(text => Result.Success(text.Length));

        bound.TryGetValue(out int length).ShouldBeTrue();
        length.ShouldBe(3);
    }

    [Fact]
    public void Bind_OnSuccessWithFailedInner_ReturnsInnerError()
    {
        var result = Result.Success("abc");

        Result<int> bound = result.Bind<int>(text => Result.Failure<int>(SampleError()));

        bound.TryGetError(out Error error).ShouldBeTrue();
        error.Code.ShouldBe(ErrorCode.SolutionNotFound);
    }

    [Fact]
    public void Bind_OnFailure_DoesNotInvokeContinuation()
    {
        var failed = Result.Failure<string>(SampleError());
        bool continuationWasCalled = false;

        Result<int> bound = failed.Bind(text =>
        {
            continuationWasCalled = true;
            return Result.Success(text.Length);
        });

        continuationWasCalled.ShouldBeFalse();
        bound.TryGetError(out Error error).ShouldBeTrue();
        error.Code.ShouldBe(ErrorCode.SolutionNotFound);
    }

    [Fact]
    public void Match_OnSuccess_InvokesSuccessBranch()
    {
        var result = Result.Success(7);

        string text = result.Match(
            onSuccess: value => $"value {value}",
            onFailure: error => $"error {error.Code}");

        text.ShouldBe("value 7");
    }

    [Fact]
    public void Match_OnFailure_InvokesFailureBranch()
    {
        var result = Result.Failure<int>(SampleError());

        string text = result.Match(
            onSuccess: value => $"value {value}",
            onFailure: error => $"error {error.Code}");

        text.ShouldBe("error SolutionNotFound");
    }

    [Fact]
    public void ResultWithoutValue_Match_OnSuccess_InvokesSuccessBranch()
    {
        var result = Result.Success();

        string text = result.Match(
            onSuccess: () => "done",
            onFailure: error => error.Message);

        text.ShouldBe("done");
    }

    [Fact]
    public void ResultWithoutValue_Match_OnFailure_InvokesFailureBranch()
    {
        var result = Result.Failure(SampleError());

        string text = result.Match(
            onSuccess: () => "done",
            onFailure: error => error.Message);

        text.ShouldBe("Solution is missing.");
    }

    [Fact]
    public void ResultWithoutValue_Bind_OnSuccess_InvokesContinuation()
    {
        var result = Result.Success();

        Result bound = result.Bind(() => Result.Failure(SampleError()));

        bound.TryGetError(out Error error).ShouldBeTrue();
        error.Code.ShouldBe(ErrorCode.SolutionNotFound);
    }

    [Fact]
    public void ResultWithoutValue_Bind_OnFailure_KeepsErrorWithoutInvokingContinuation()
    {
        var failed = Result.Failure(SampleError());
        bool continuationWasCalled = false;

        Result bound = failed.Bind(() =>
        {
            continuationWasCalled = true;
            return Result.Success();
        });

        continuationWasCalled.ShouldBeFalse();
        bound.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Error_ConvertsImplicitlyToResult()
    {
        Result result = SampleError();

        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void FromValue_Value_IsSuccessWithThatValue()
    {
        var result = Result.FromValue(5);

        result.TryGetValue(out int value).ShouldBeTrue();
        value.ShouldBe(5);
    }

    [Fact]
    public void FromValue_NullString_BecomesUnexpectedFailure()
    {
        var result = Result.FromValue<string>(null!);

        result.TryGetError(out Error error).ShouldBeTrue();
        error.Code.ShouldBe(ErrorCode.Unexpected);
    }
}
