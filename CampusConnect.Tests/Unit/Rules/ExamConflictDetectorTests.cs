namespace CampusConnect.Tests.Unit.Rules;

using CampusConnect.Application.Rules;
using FluentAssertions;

/// <summary>
/// Exam scheduling conflicts. The overlap boundary is the part that matters: an inclusive
/// comparison on either edge would block two legitimate back-to-back sittings in one room.
/// </summary>
public class ExamConflictDetectorTests
{
    private static readonly DateTime Start = new(2026, 10, 20, 9, 0, 0, DateTimeKind.Local);
    private static readonly Guid Room = Guid.NewGuid();
    private static readonly Guid Invigilator = Guid.NewGuid();

    private static ExistingExamSlot Existing(
        DateTime startsAt,
        DateTime endsAt,
        Guid? room = null,
        Guid? invigilator = null,
        Guid? examId = null) => new(
            examId ?? Guid.NewGuid(), "Existing exam", startsAt, endsAt, room, invigilator);

    private static ExamScheduleRequest Request(
        DateTime startsAt,
        DateTime endsAt,
        Guid? room = null,
        Guid? invigilator = null,
        Guid? excludingExamId = null,
        IReadOnlyList<ExistingExamSlot>? existing = null) => new(
            excludingExamId, startsAt, endsAt, room, invigilator, existing ?? []);

    [Fact]
    public void Evaluate_WithNoExistingExams_ShouldAllow()
    {
        var decision = ExamConflictDetector.Evaluate(
            Request(Start, Start.AddHours(2), Room, Invigilator));

        decision.CanSchedule.Should().BeTrue();
        decision.Violations.Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_WhenTheExamEndsBeforeItStarts_ShouldReject()
    {
        // A zero or negative-length window would never overlap anything, so it would pass
        // every conflict check while being unschedulable.
        var decision = ExamConflictDetector.Evaluate(
            Request(Start, Start));

        decision.CanSchedule.Should().BeFalse();
        decision.Violations.Should().ContainSingle(v => v.Code == ResultRuleCodes.InvalidExamWindow);
    }

    [Fact]
    public void Evaluate_WhenRoomIsAlreadyBooked_ShouldReject()
    {
        var decision = ExamConflictDetector.Evaluate(
            Request(
                Start, Start.AddHours(2), room: Room,
                existing: [Existing(Start.AddHours(1), Start.AddHours(3), room: Room)]));

        decision.CanSchedule.Should().BeFalse();
        decision.Violations.Should().ContainSingle(v => v.Code == ResultRuleCodes.RoomAlreadyInUse);
    }

    [Fact]
    public void Evaluate_WhenInvigilatorIsAlreadySupervisingElsewhere_ShouldReject()
    {
        // The room may be free and the exam still be unstaffable.
        var decision = ExamConflictDetector.Evaluate(
            Request(
                Start, Start.AddHours(2), room: Room, invigilator: Invigilator,
                existing: [Existing(Start.AddHours(1), Start.AddHours(3), invigilator: Invigilator)]));

        decision.CanSchedule.Should().BeFalse();
        decision.Violations.Should().ContainSingle(v => v.Code == ResultRuleCodes.InvigilatorAlreadyBusy);
    }

    [Fact]
    public void Evaluate_WhenBothRoomAndInvigilatorClash_ShouldReportBoth()
    {
        // One fix pass should be enough; reporting only the first sends the scheduler round
        // the loop a second time.
        var decision = ExamConflictDetector.Evaluate(
            Request(
                Start, Start.AddHours(2), room: Room, invigilator: Invigilator,
                existing: [Existing(Start.AddHours(1), Start.AddHours(3), Room, Invigilator)]));

        decision.CanSchedule.Should().BeFalse();
        decision.Violations.Should().HaveCount(2);
    }

    [Fact]
    public void Evaluate_BackToBackInTheSameRoom_ShouldAllow()
    {
        // The overlap test is half-open, so an exam ending exactly when the next begins is not
        // a clash. An inclusive comparison would block the ordinary exam-day timetable.
        var decision = ExamConflictDetector.Evaluate(
            Request(
                Start, Start.AddHours(2), room: Room,
                existing: [Existing(Start.AddHours(2), Start.AddHours(4), room: Room)]));

        decision.CanSchedule.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WhenReEditingTheSameExam_ShouldIgnoreItsOwnSlot()
    {
        // An exam already in that room at that time is the exam being edited. Comparing it
        // against itself would make every edit report a permanent conflict.
        var own = Existing(Start, Start.AddHours(2), Room, Invigilator);

        var decision = ExamConflictDetector.Evaluate(
            Request(Start, Start.AddHours(2), Room, Invigilator, own.ExamId, [own]));

        decision.CanSchedule.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WhenRoomIsNotSpecified_ShouldNotReportARoomConflict()
    {
        // Two unassigned exams are not a room clash. Comparing null against null would block
        // every pending-room exam against every other.
        var decision = ExamConflictDetector.Evaluate(
            Request(
                Start, Start.AddHours(2), room: null,
                existing: [Existing(Start.AddHours(1), Start.AddHours(3), room: null)]));

        decision.CanSchedule.Should().BeTrue();
    }
}
