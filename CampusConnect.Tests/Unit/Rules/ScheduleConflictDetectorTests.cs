namespace CampusConnect.Tests.Unit.Rules;

using CampusConnect.Application.Rules;
using CampusConnect.Domain.Enums;
using FluentAssertions;

/// <summary>
/// Schedule conflict suite. The overlap boundary cases matter most: getting them wrong
/// either rejects every consecutive class or allows genuine double-booking.
/// </summary>
public class ScheduleConflictDetectorTests
{
    private static readonly Guid TeacherId = Guid.Parse("aaaaaaaa-1111-1111-1111-111111111111");
    private static readonly Guid OtherTeacherId = Guid.Parse("aaaaaaaa-2222-2222-2222-222222222222");
    private static readonly Guid RoomId = Guid.Parse("bbbbbbbb-1111-1111-1111-111111111111");
    private static readonly Guid OtherRoomId = Guid.Parse("bbbbbbbb-2222-2222-2222-222222222222");
    private static readonly Guid OfferingId = Guid.Parse("cccccccc-1111-1111-1111-111111111111");
    private static readonly Guid OtherOfferingId = Guid.Parse("cccccccc-2222-2222-2222-222222222222");

    private static ScheduleRequest Valid(params ExistingScheduleSlot[] slots) => new(
        ExcludingScheduleId: null,
        OfferingId: OfferingId,
        CourseCode: "CSE201",
        SectionCode: "A",
        TeacherId: TeacherId,
        TeacherName: "Dr Ayesha",
        ClassroomId: RoomId,
        ClassroomCode: "A-305",
        ClassroomCapacity: 40,
        ClassroomRoomType: RoomType.Lecture,
        RequiredRoomType: RoomType.Lecture,
        RequiredCapacity: 30,
        DayOfWeek: DayOfWeek.Monday,
        StartTime: new TimeOnly(10, 0),
        EndTime: new TimeOnly(11, 0),
        ExistingSlots: slots);

    private static ExistingScheduleSlot Slot(
        Guid? offeringId = null,
        Guid? teacherId = null,
        Guid? classroomId = null,
        DayOfWeek day = DayOfWeek.Monday,
        TimeOnly? start = null,
        TimeOnly? end = null,
        int capacity = 40,
        RoomType roomType = RoomType.Lecture) => new(
            ScheduleId: Guid.NewGuid(),
            OfferingId: offeringId ?? OtherOfferingId,
            OfferingLabel: "CSE101 Section B",
            DayOfWeek: day,
            StartTime: start ?? new TimeOnly(12, 0),
            EndTime: end ?? new TimeOnly(13, 0),
            ClassroomId: classroomId ?? OtherRoomId,
            ClassroomCode: "A-201",
            ClassroomCapacity: capacity,
            TeacherId: teacherId ?? OtherTeacherId,
            TeacherName: "Dr Ayesha");

    private static bool HasCode(ScheduleDecision decision, string code)
        => decision.Conflicts.Any(c => c.Code == code);

    // ---- Happy path ----------------------------------------------------
    [Fact]
    public void Evaluate_WhenNoExistingSlots_ShouldAllow()
    {
        var decision = ScheduleConflictDetector.Evaluate(Valid());

        decision.IsValid.Should().BeTrue();
        decision.Conflicts.Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_WhenExistingSlotOnDifferentDay_ShouldAllow()
    {
        var decision = ScheduleConflictDetector.Evaluate(
            Valid(Slot(day: DayOfWeek.Tuesday, start: new TimeOnly(10, 0), end: new TimeOnly(11, 0))));

        decision.IsValid.Should().BeTrue();
    }

    // ---- Teacher -------------------------------------------------------
    [Fact]
    public void Evaluate_WhenTeacherAlreadyBusy_ShouldBlock()
    {
        var decision = ScheduleConflictDetector.Evaluate(
            Valid(Slot(teacherId: TeacherId, start: new TimeOnly(10, 30), end: new TimeOnly(11, 30))));

        decision.IsValid.Should().BeFalse();
        HasCode(decision, ScheduleRuleCodes.TeacherBusy).Should().BeTrue();
        decision.Conflicts.First().Message.Should().Contain("Dr Ayesha");
    }

    [Fact]
    public void Evaluate_WhenTeacherBusyButDifferentDay_ShouldAllow()
    {
        var decision = ScheduleConflictDetector.Evaluate(
            Valid(Slot(teacherId: TeacherId, day: DayOfWeek.Wednesday)));

        decision.IsValid.Should().BeTrue();
    }

    // ---- Classroom -----------------------------------------------------
    [Fact]
    public void Evaluate_WhenClassroomAlreadyBooked_ShouldBlock()
    {
        var decision = ScheduleConflictDetector.Evaluate(
            Valid(Slot(classroomId: RoomId, start: new TimeOnly(10, 30), end: new TimeOnly(11, 30))));

        decision.IsValid.Should().BeFalse();
        HasCode(decision, ScheduleRuleCodes.ClassroomBusy).Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WhenRoomFreeButTeacherBusy_ShouldReportOnlyTeacherConflict()
    {
        var decision = ScheduleConflictDetector.Evaluate(
            Valid(Slot(teacherId: TeacherId, classroomId: OtherRoomId,
                start: new TimeOnly(10, 30), end: new TimeOnly(11, 30))));

        decision.IsValid.Should().BeFalse();
        HasCode(decision, ScheduleRuleCodes.TeacherBusy).Should().BeTrue();
        HasCode(decision, ScheduleRuleCodes.ClassroomBusy).Should().BeFalse();
    }

    // ---- Section -------------------------------------------------------
    [Fact]
    public void Evaluate_WhenSameOfferingOverlaps_ShouldBlock()
    {
        // Two sections of one course cannot overlap: the students are the same people.
        var decision = ScheduleConflictDetector.Evaluate(
            Valid(Slot(offeringId: OfferingId, start: new TimeOnly(10, 30), end: new TimeOnly(11, 30))));

        decision.IsValid.Should().BeFalse();
        HasCode(decision, ScheduleRuleCodes.SectionBusy).Should().BeTrue();
    }

    // ---- Overlap boundaries (the important cases) ----------------------
    [Fact]
    public void Evaluate_WhenSlotEndsExactlyWhenNewBegins_ShouldAllow()
    {
        // 09:00-10:00 then 10:00-11:00 is a normal back-to-back timetable.
        var decision = ScheduleConflictDetector.Evaluate(
            Valid(Slot(teacherId: TeacherId, classroomId: RoomId,
                start: new TimeOnly(9, 0), end: new TimeOnly(10, 0))));

        decision.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WhenSlotStartsExactlyWhenNewEnds_ShouldAllow()
    {
        var decision = ScheduleConflictDetector.Evaluate(
            Valid(Slot(teacherId: TeacherId, classroomId: RoomId,
                start: new TimeOnly(11, 0), end: new TimeOnly(12, 0))));

        decision.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WhenOverlapIsOneMinute_ShouldBlock()
    {
        var decision = ScheduleConflictDetector.Evaluate(
            Valid(Slot(teacherId: TeacherId, classroomId: RoomId,
                start: new TimeOnly(10, 59), end: new TimeOnly(12, 0))));

        decision.IsValid.Should().BeFalse();
        HasCode(decision, ScheduleRuleCodes.TeacherBusy).Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WhenFullyContained_ShouldBlock()
    {
        var decision = ScheduleConflictDetector.Evaluate(
            Valid(Slot(teacherId: TeacherId, classroomId: RoomId,
                start: new TimeOnly(9, 30), end: new TimeOnly(11, 30))));

        decision.IsValid.Should().BeFalse();
    }

    [Fact]
    public void Evaluate_WhenIdenticalTimeRange_ShouldBlock()
    {
        var decision = ScheduleConflictDetector.Evaluate(
            Valid(Slot(teacherId: TeacherId, classroomId: RoomId,
                start: new TimeOnly(10, 0), end: new TimeOnly(11, 0))));

        decision.IsValid.Should().BeFalse();
    }

    // ---- Invalid input -------------------------------------------------
    [Fact]
    public void Evaluate_WhenEndIsNotAfterStart_ShouldBlock()
    {
        var request = Valid() with { StartTime = new TimeOnly(11, 0), EndTime = new TimeOnly(10, 0) };

        var decision = ScheduleConflictDetector.Evaluate(request);

        decision.IsValid.Should().BeFalse();
        HasCode(decision, ScheduleRuleCodes.InvalidTimeRange).Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WhenStartEqualsEnd_ShouldBlock()
    {
        var request = Valid() with { StartTime = new TimeOnly(10, 0), EndTime = new TimeOnly(10, 0) };

        ScheduleConflictDetector.Evaluate(request).IsValid.Should().BeFalse();
    }

    // ---- Room suitability ----------------------------------------------
    [Fact]
    public void Evaluate_WhenRoomTooSmall_ShouldBlock()
    {
        var request = Valid() with { ClassroomCapacity = 20, RequiredCapacity = 30 };

        var decision = ScheduleConflictDetector.Evaluate(request);

        decision.IsValid.Should().BeFalse();
        HasCode(decision, ScheduleRuleCodes.ClassroomTooSmall).Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WhenRoomExactlyFitsCapacity_ShouldAllow()
    {
        var request = Valid() with { ClassroomCapacity = 30, RequiredCapacity = 30 };

        ScheduleConflictDetector.Evaluate(request).IsValid.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WhenLabCoursePlacedInLectureRoom_ShouldBlock()
    {
        var request = Valid() with
        {
            CourseCode = "CSE102L",
            RequiredRoomType = RoomType.Lab,
            ClassroomRoomType = RoomType.Lecture
        };

        var decision = ScheduleConflictDetector.Evaluate(request);

        decision.IsValid.Should().BeFalse();
        HasCode(decision, ScheduleRuleCodes.RoomTypeMismatch).Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WhenLabCoursePlacedInLabRoom_ShouldAllow()
    {
        var request = Valid() with
        {
            RequiredRoomType = RoomType.Lab,
            ClassroomRoomType = RoomType.Lab
        };

        ScheduleConflictDetector.Evaluate(request).IsValid.Should().BeTrue();
    }

    // ---- Editing -------------------------------------------------------
    [Fact]
    public void Evaluate_WhenEditingSlot_ShouldIgnoreItself()
    {
        var slot = Slot(teacherId: TeacherId, classroomId: RoomId,
            start: new TimeOnly(10, 0), end: new TimeOnly(11, 0));

        // Editing the very slot that clashes with itself must not report a conflict.
        var request = Valid(slot) with { ExcludingScheduleId = slot.ScheduleId };

        ScheduleConflictDetector.Evaluate(request).IsValid.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WhenEditingIntoAnotherSlot_ShouldStillBlock()
    {
        var mine = Slot(teacherId: TeacherId, classroomId: RoomId,
            start: new TimeOnly(14, 0), end: new TimeOnly(15, 0));
        var theirs = Slot(teacherId: TeacherId, classroomId: RoomId,
            start: new TimeOnly(10, 30), end: new TimeOnly(11, 30));

        var request = Valid(mine, theirs) with
        {
            ExcludingScheduleId = mine.ScheduleId,
            StartTime = new TimeOnly(11, 0),
            EndTime = new TimeOnly(12, 0)
        };

        // Excluding itself must not hide a genuine clash with someone else.
        ScheduleConflictDetector.Evaluate(request).IsValid.Should().BeFalse();
    }

    // ---- Aggregation ---------------------------------------------------
    [Fact]
    public void Evaluate_WhenTeacherAndRoomBothBusy_ShouldReportBoth()
    {
        var decision = ScheduleConflictDetector.Evaluate(
            Valid(Slot(teacherId: TeacherId, classroomId: RoomId,
                start: new TimeOnly(10, 0), end: new TimeOnly(11, 0))));

        decision.IsValid.Should().BeFalse();
        HasCode(decision, ScheduleRuleCodes.TeacherBusy).Should().BeTrue();
        HasCode(decision, ScheduleRuleCodes.ClassroomBusy).Should().BeTrue();
    }

    [Fact]
    public void Evaluate_ShouldIgnoreSlotsOnOtherDaysEntirely()
    {
        var slots = Enumerable.Range(0, 7)
            .Select(i => Slot(
                teacherId: TeacherId,
                classroomId: RoomId,
                day: (DayOfWeek)(((int)DayOfWeek.Monday + i) % 7),
                start: new TimeOnly(10, 0),
                end: new TimeOnly(11, 0)))
            .ToArray();

        var decision = ScheduleConflictDetector.Evaluate(Valid(slots));

        // Exactly one of the seven days can actually clash.
        decision.Conflicts.Should().ContainSingle(c => c.Code == ScheduleRuleCodes.TeacherBusy);
    }
}
