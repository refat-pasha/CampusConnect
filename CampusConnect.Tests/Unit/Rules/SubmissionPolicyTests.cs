namespace CampusConnect.Tests.Unit.Rules;

using CampusConnect.Application.Rules;
using CampusConnect.Domain.Enums;
using FluentAssertions;

/// <summary>
/// Submission and grading rules. The deadline boundary is the part that matters: getting it
/// wrong either locks a student out of work they were entitled to submit, or quietly records
/// a late submission as an ordinary one.
/// </summary>
public class SubmissionPolicyTests
{
    private static readonly DateTime Deadline = new(2026, 10, 10, 23, 59, 0, DateTimeKind.Local);
    private static readonly DateTime Before = Deadline.AddHours(-1);
    private static readonly DateTime After = Deadline.AddHours(1);

    private static SubmissionRequest Request(
        DateTime now,
        bool allowsLate = true,
        SubmissionStatus current = SubmissionStatus.NotSubmitted,
        bool isGraded = true) => new(
            AssignmentId: Guid.NewGuid(),
            StudentId: Guid.NewGuid(),
            DueAt: Deadline,
            Now: now,
            AllowsLateSubmission: allowsLate,
            IsGraded: isGraded,
            CurrentStatus: current);

    [Fact]
    public void Submit_OnTime_ShouldBeAcceptedAsSubmitted()
    {
        var decision = SubmissionPolicy.Evaluate(Request(Before));

        decision.CanSubmit.Should().BeTrue();
        decision.Status.Should().Be(SubmissionStatus.Submitted);
        decision.Violations.Should().BeEmpty();
    }

    [Fact]
    public void Submit_ExactlyOnTheDeadline_ShouldCountAsOnTime()
    {
        // The deadline is inclusive: work handed in at 23:59:00 has been submitted in time.
        // Treating it as exclusive would fail every student who submits in the final minute.
        var decision = SubmissionPolicy.Evaluate(Request(Deadline));

        decision.CanSubmit.Should().BeTrue();
        decision.Status.Should().Be(SubmissionStatus.Submitted);
    }

    [Fact]
    public void Submit_OneSecondLate_ShouldBeMarkedLateNotRejected()
    {
        var decision = SubmissionPolicy.Evaluate(Request(Deadline.AddSeconds(1)));

        decision.CanSubmit.Should().BeTrue();
        decision.Status.Should().Be(SubmissionStatus.Late);
    }

    [Fact]
    public void Submit_WhenLateNotAllowed_ShouldBeRejected()
    {
        var decision = SubmissionPolicy.Evaluate(Request(After, allowsLate: false));

        decision.CanSubmit.Should().BeFalse();
        decision.Status.Should().Be(SubmissionStatus.NotSubmitted);
        decision.Violations.Should().ContainSingle()
            .Which.Code.Should().Be(AssignmentRuleCodes.DeadlinePassed);
    }

    [Fact]
    public void Submit_WhenAlreadyGraded_ShouldBeRejected()
    {
        // A graded submission is final. Allowing a re-upload would discard marks a teacher
        // has already awarded.
        var decision = SubmissionPolicy.Evaluate(
            Request(Before, current: SubmissionStatus.Graded));

        decision.CanSubmit.Should().BeFalse();
        decision.Violations.Should().ContainSingle()
            .Which.Code.Should().Be(AssignmentRuleCodes.AlreadyGraded);
    }

    [Fact]
    public void Submit_WhenResubmittingOnTime_ShouldRemainOnTime()
    {
        // Replacing a file before the deadline must not turn the record late.
        var decision = SubmissionPolicy.Evaluate(
            Request(Before, current: SubmissionStatus.Submitted));

        decision.CanSubmit.Should().BeTrue();
        decision.Status.Should().Be(SubmissionStatus.Submitted);
    }
}

/// <summary>Grading rules: what a teacher may record, and what must be rejected outright.</summary>
public class GradingPolicyTests
{
    private static GradingRequest Request(
        decimal marks,
        decimal max = 10m,
        bool isGraded = true,
        SubmissionStatus current = SubmissionStatus.Submitted) => new(
            AssignmentId: Guid.NewGuid(),
            MarksAwarded: marks,
            MaxMarks: max,
            IsGraded: isGraded,
            CurrentStatus: current);

    [Fact]
    public void Grade_ValidMarks_ShouldBeAccepted()
    {
        var decision = SubmissionPolicy.Evaluate(Request(8m));

        decision.IsValid.Should().BeTrue();
        decision.Violations.Should().BeEmpty();
    }

    [Fact]
    public void Grade_WhenNothingSubmitted_ShouldBeRejected()
    {
        var decision = SubmissionPolicy.Evaluate(
            Request(8m, current: SubmissionStatus.NotSubmitted));

        decision.IsValid.Should().BeFalse();
        decision.Violations.Should().ContainSingle()
            .Which.Code.Should().Be(AssignmentRuleCodes.NoFileUploaded);
    }

    [Fact]
    public void Grade_AboveMaximum_ShouldBeRejectedNotClamped()
    {
        // Rejected rather than clamped: silently reducing 12 to 10 would hide a data-entry
        // mistake from the teacher who made it.
        var decision = SubmissionPolicy.Evaluate(Request(12m));

        decision.IsValid.Should().BeFalse();
        decision.Violations.Should().ContainSingle()
            .Which.Code.Should().Be(AssignmentRuleCodes.MarksExceedMaximum);
    }

    [Fact]
    public void Grade_NegativeMarks_ShouldBeRejected()
    {
        var decision = SubmissionPolicy.Evaluate(Request(-1m));

        decision.IsValid.Should().BeFalse();
        decision.Violations.Should().ContainSingle()
            .Which.Code.Should().Be(AssignmentRuleCodes.InvalidMarks);
    }

    [Fact]
    public void Grade_OnUngradedAssignment_ShouldBeRejected()
    {
        var decision = SubmissionPolicy.Evaluate(Request(5m, isGraded: false));

        decision.IsValid.Should().BeFalse();
        decision.Violations.Should().ContainSingle()
            .Which.Code.Should().Be(AssignmentRuleCodes.InvalidMarks);
    }

    [Fact]
    public void Grade_ExactlyMaximum_ShouldBeAccepted()
        => SubmissionPolicy.Evaluate(Request(10m)).IsValid.Should().BeTrue();

    [Fact]
    public void Grade_OfALateSubmission_ShouldStillBeAccepted()
    {
        // Late work is still real work. A teacher must be able to mark it.
        var decision = SubmissionPolicy.Evaluate(
            Request(7m, current: SubmissionStatus.Late));

        decision.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(8.5, 10, 85)]
    [InlineData(0, 10, 0)]
    [InlineData(10, 10, 100)]
    public void Percentage_ShouldBeExact(decimal marks, decimal max, decimal expected)
        => SubmissionPolicy.Percentage(marks, max).Should().Be(expected);

    [Fact]
    public void Percentage_WhenUngraded_ShouldBeNull()
        => SubmissionPolicy.Percentage(null, 10m).Should().BeNull();

    [Fact]
    public void Percentage_WhenMaxIsZero_ShouldBeNull()
    {
        // Dividing by zero is not a grade; returning null keeps the caller from showing NaN.
        SubmissionPolicy.Percentage(5m, 0m).Should().BeNull();
    }

    [Fact]
    public void Percentage_ShouldRoundToTwoPlacesAwayFromZero()
        => SubmissionPolicy.Percentage(29m, 32m).Should().Be(90.63m);
}
