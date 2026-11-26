using Errify.SharedKernel.Results;
using FluentAssertions;

namespace Errify.Tests.Unit.SharedKernel;

[Trait("Category", "Unit")]
public sealed class ResultTests
{
    [Fact]
    public void Result_Success_ShouldHaveNoErrorAndBeSuccessful()
    {
        var result = Result.Success();

        result.IsSuccess.Should().BeTrue();
        result.IsFailure.Should().BeFalse();
        result.Error.Should().Be(Error.None);
    }

    [Fact]
    public void Result_SuccessGeneric_ShouldCarryValueAndNoError()
    {
        var result = Result.Success(42);

        result.IsSuccess.Should().BeTrue();
        result.IsFailure.Should().BeFalse();
        result.Error.Should().Be(Error.None);
        result.Value.Should().Be(42);
    }

    [Fact]
    public void Result_Failure_CarriesStableErrorCode()
    {
        var error = new Error("Learning.InvalidAnswer", "Answer cannot be empty.");

        var result = Result.Failure(error);

        result.IsSuccess.Should().BeFalse();
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(error);
        result.Error.Code.Should().Be("Learning.InvalidAnswer");
        result.Error.Message.Should().Be("Answer cannot be empty.");
    }

    [Fact]
    public void Result_FailureGeneric_ShouldThrowInvalidOperationExceptionWhenAccessingValue()
    {
        var error = new Error("Question.NotFound", "Question was not found.");

        var result = Result.Failure<string>(error);

        result.IsFailure.Should().BeTrue();
        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Be(error);

        Action act = () => _ = result.Value;

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Result_FailureWithErrorNone_ShouldThrowArgumentException()
    {
        Action nonGenericAct = () => Result.Failure(Error.None);
        Action genericAct = () => Result.Failure<int>(Error.None);

        nonGenericAct.Should().Throw<ArgumentException>();
        genericAct.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Result_FailureWithEmptyErrorCode_ShouldThrowArgumentException()
    {
        var invalidError = new Error("   ", "Missing error code.");

        Action act = () => Result.Failure(invalidError);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Result_SuccessWithNonEmptyError_ShouldThrowArgumentException()
    {
        var error = new Error("Invalid.State", "Success must not have an error.");

        Action act = () => _ = new InvalidSuccessResult(error);

        act.Should().Throw<ArgumentException>();
    }

    private sealed class InvalidSuccessResult : Result
    {
        public InvalidSuccessResult(Error error)
            : base(true, error)
        {
        }
    }
}
