namespace CampusConnect.Tests.Unit.Common;

using CampusConnect.Domain.Common;
using FluentAssertions;
using Xunit;

public class ResultTests
{
    [Fact]
    public void SuccessResult_ShouldBeSuccessful()
    {
        var result = Result.Success();

        result.IsSuccess.Should().BeTrue();
        result.IsFailure.Should().BeFalse();
        result.Error.Should().BeNull();
    }

    [Fact]
    public void FailureResult_ShouldCarryError()
    {
        var result = Result.Failure(Error.Rule("credit_limit", "Credit limit exceeded."));

        result.IsSuccess.Should().BeFalse();
        result.IsFailure.Should().BeTrue();
        result.Error.Should().NotBeNull();
        result.Error!.Code.Should().Be("credit_limit");
    }

    [Fact]
    public void SuccessfulResult_WithValue_ShouldExposeValue()
    {
        var result = Result<string>.Success("CSE-101");

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("CSE-101");
    }

    [Fact]
    public void FailedResult_AccessingValue_ShouldThrow()
    {
        var result = Result<string>.Fail("not_found", "Student not found.");

        var action = () => result.Value;

        action.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ValueOr_ShouldReturnFallbackOnFailure()
    {
        var failed = Result<string>.Fail("not_found", "Student not found.");
        var succeeded = Result<string>.Success("CSE-101");

        failed.ValueOr("fallback").Should().Be("fallback");
        succeeded.ValueOr("fallback").Should().Be("CSE-101");
    }

    [Fact]
    public void TryGetValue_ShouldIndicateSuccess()
    {
        var succeeded = Result<int>.Success(42);
        var failed = Result<int>.Fail("error", "Failed.");

        succeeded.TryGetValue(out var value).Should().BeTrue();
        value.Should().Be(42);

        failed.TryGetValue(out _).Should().BeFalse();
    }

    [Fact]
    public void ImplicitConversion_FromValue_ShouldCreateSuccess()
    {
        Result<Guid> result = Guid.NewGuid();

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotBeEmpty();
    }
}
