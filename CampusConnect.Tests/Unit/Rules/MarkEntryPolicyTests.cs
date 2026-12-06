namespace CampusConnect.Tests.Unit.Rules;

using CampusConnect.Application.Rules;
using CampusConnect.Domain.Enums;
using FluentAssertions;

/// <summary>
/// Mark validation. The cases that matter are the ones where a silent pass would corrupt a
/// student's record: a mark above the maximum quietly clamped, or a published grade reopened.
/// </summary>
public class MarkEntryPolicyTests
{
    private static readonly IReadOnlyList<GradeBandRule> Bands =
    [
        new("A", 80m, 101m, 4.00m, true),
        new("B", 70m, 80m, 3.50m, true),
        new("C", 60m, 70m, 3.00m, true),
        new("F", 0m, 60m, 0.00m, false)
    ];

    private static MarkEntryRequest Request(
        decimal attendance = 8m,
        decimal assignment = 8m,
        decimal midterm = 16m,
        decimal @final = 48m,
        ResultStatus status = ResultStatus.Pending) => new(
            Guid.NewGuid(),
            new MarkComponents(attendance, assignment, midterm, @final, 10m, 10m, 20m, 60m),
            10m, 10m, 20m, 60m,
            status);

    [Fact]
    public void Evaluate_WithValidMarks_ShouldGradeThem()
    {
        var decision = MarkEntryPolicy.Evaluate(Request(), Bands);

        decision.IsValid.Should().BeTrue();
        decision.Percentage.Should().Be(80m);
        decision.Grade!.Letter.Should().Be("A");
        decision.Grade.IsPass.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WhenMarksExceedAMaximum_ShouldRejectRatherThanClamp()
    {
        // Clamping would award a passing grade on a mark the teacher mistyped. The teacher has
        // to see the rejection, because only they know which of the two numbers is wrong.
        var decision = MarkEntryPolicy.Evaluate(Request(@final: 61m), Bands);

        decision.IsValid.Should().BeFalse();
        decision.Violations.Should().ContainSingle(v => v.Code == ResultRuleCodes.MarksExceedMaximum);
    }

    [Fact]
    public void Evaluate_WhenAnyComponentIsNegative_ShouldReject()
    {
        var decision = MarkEntryPolicy.Evaluate(Request(attendance: -1m), Bands);

        decision.IsValid.Should().BeFalse();
        decision.Violations.Should().ContainSingle(v => v.Code == ResultRuleCodes.NegativeMarks);
    }

    [Theory]
    [InlineData(ResultStatus.Published)]
    [InlineData(ResultStatus.Failed)]
    public void Evaluate_WhenAlreadyPublished_ShouldRefuseToReopen(ResultStatus status)
    {
        // A student may have already read this grade and relied on it. Letting a teacher edit
        // it afterwards makes the transcript an unreliable record.
        var decision = MarkEntryPolicy.Evaluate(Request(status: status), Bands);

        decision.IsValid.Should().BeFalse();
        decision.Grade.Should().BeNull();
    }

    [Fact]
    public void Evaluate_WithNoBands_ShouldRefuseRatherThanGradeBlindly()
    {
        var decision = MarkEntryPolicy.Evaluate(Request(), []);

        decision.IsValid.Should().BeFalse();
        decision.Violations.Should().ContainSingle(v => v.Code == ResultRuleCodes.NoActiveGradeScale);
    }

    [Fact]
    public void Evaluate_ShouldReportEveryOffendingComponentAtOnce()
    {
        // A teacher correcting a whole sheet should not have to save four times to find out
        // which of the four fields the system objects to.
        var decision = MarkEntryPolicy.Evaluate(
            Request(attendance: 11m, assignment: 11m, midterm: 21m, @final: 61m), Bands);

        decision.IsValid.Should().BeFalse();
        decision.Violations.Count(v => v.Code == ResultRuleCodes.MarksExceedMaximum).Should().Be(4);
    }

    [Fact]
    public void Evaluate_WhenAMarkIsExactlyAtItsMaximum_ShouldAccept()
    {
        var decision = MarkEntryPolicy.Evaluate(
            Request(attendance: 10m, assignment: 10m, midterm: 20m, @final: 60m), Bands);

        decision.IsValid.Should().BeTrue();
        decision.Percentage.Should().Be(100m);
        decision.Grade!.Letter.Should().Be("A");
    }
}
