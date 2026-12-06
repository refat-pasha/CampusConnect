namespace CampusConnect.Tests.Unit.Rules;

using CampusConnect.Application.Rules;
using CampusConnect.Domain.Enums;
using FluentAssertions;

/// <summary>
/// The registration rule suite. Names follow the agreed convention
/// Method_WhenCondition_ShouldOutcome, so a failure reads as a rule statement.
/// </summary>
public class RegistrationRuleEngineTests
{
    // ---- Fixtures ------------------------------------------------------
    private static readonly Guid StudentId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OfferingId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid PrereqCourseId = Guid.Parse("44444444-4444-4444-4444-444444444444");

    /// <summary>
    /// A request that satisfies every rule, so each test can break exactly one thing and
    /// be certain the failure came from the rule under test.
    /// </summary>
    private static RegistrationRequest Valid() => new(
            OfferingId: OfferingId,
            CourseCode: "CSE202",
            CourseTitle: "Database Systems",
            CourseCredits: 3m,
            CourseLevel: 200,
            OfferingIsOpen: true,
            SeatsRemaining: 10,
            IsRegistrationWindowOpen: true,
            IsDropWindowOpen: false,
            IsCurrentSemester: true,
            StudentId: StudentId,
            StudentStatus: StudentStatus.Active,
            SemesterNumber: 3,
            CurrentRegisteredCredits: 9m,
            MinimumCredits: 9m,
            MaximumCredits: 18m,
            ProbationMaximumCredits: 12m,
            AlreadyRegistered: false,
            Prerequisites: [],
            CompletedPrerequisites: [],
            IsCourseInStudentCurriculum: true,
            CurriculumSemesterNumber: 3);

    private static PrerequisiteRequirement Prerequisite(decimal minGradePoint = 2.00m) =>
        new(PrereqCourseId, "CSE201", "Object-Oriented Programming", minGradePoint);

    private static PrerequisiteAttempt Passed(decimal gradePoint = 3.50m) =>
        new(PrereqCourseId, gradePoint, Passed: true);

    private static PrerequisiteAttempt FailedAttempt() => new(PrereqCourseId, 0.50m, Passed: false);

    private static bool HasCode(RegistrationDecision decision, string code)
        => decision.Violations.Any(v => v.Code == code);

    // ---- Happy path ----------------------------------------------------
    [Fact]
    public void Evaluate_WhenStudentIsEligible_ShouldAllowRegistration()
    {
        var decision = RegistrationRuleEngine.Evaluate(Valid());

        decision.CanRegister.Should().BeTrue();
        decision.Violations.Should().BeEmpty();
        decision.ProjectedCredits.Should().Be(12m);
    }

    // ---- Prerequisites -------------------------------------------------
    [Fact]
    public void Evaluate_WhenPrerequisiteNotTaken_ShouldBlockAndNameTheCourse()
    {
        var request = Valid() with
        {
            Prerequisites = [Prerequisite()],
            CompletedPrerequisites = []
        };

        var decision = RegistrationRuleEngine.Evaluate(request);

        decision.CanRegister.Should().BeFalse();
        HasCode(decision, RegistrationRuleCodes.PrerequisiteMissing).Should().BeTrue();

        // The message must identify the actual course so the student knows what to take.
        decision.Violations.Single().Message.Should().Contain("CSE201");
    }

    [Fact]
    public void Evaluate_WhenPrerequisiteFailed_ShouldBlock()
    {
        var request = Valid() with
        {
            Prerequisites = [Prerequisite()],
            CompletedPrerequisites = [FailedAttempt()]
        };

        var decision = RegistrationRuleEngine.Evaluate(request);

        decision.CanRegister.Should().BeFalse();
        HasCode(decision, RegistrationRuleCodes.PrerequisiteMissing).Should().BeTrue();
        decision.Violations.Single().Message.Should().Contain("not passed");
    }

    [Fact]
    public void Evaluate_WhenPrerequisiteGradePointTooLow_ShouldBlockWithDistinctCode()
    {
        // Passed, but only a C where the course demands a B.
        var request = Valid() with
        {
            Prerequisites = [Prerequisite(minGradePoint: 3.00m)],
            CompletedPrerequisites = [Passed(gradePoint: 2.80m)]
        };

        var decision = RegistrationRuleEngine.Evaluate(request);

        decision.CanRegister.Should().BeFalse();

        // A distinct code matters: the remedy differs from "never took it".
        HasCode(decision, RegistrationRuleCodes.PrerequisiteGradeTooLow).Should().BeTrue();
        decision.Violations.Single().Message.Should().Contain("2.80");
    }

    [Fact]
    public void Evaluate_WhenPrerequisiteGradePointExactlyMeetsMinimum_ShouldAllow()
    {
        // Boundary: 3.00 required, 3.00 earned must pass.
        var request = Valid() with
        {
            Prerequisites = [Prerequisite(minGradePoint: 3.00m)],
            CompletedPrerequisites = [Passed(gradePoint: 3.00m)]
        };

        RegistrationRuleEngine.Evaluate(request).CanRegister.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WithMultipleMissingPrerequisites_ShouldReportAllOfThem()
    {
        var request = Valid() with
        {
            Prerequisites =
            [
                new(PrereqCourseId, "CSE201", "OOP", 2.00m),
                new(Guid.Parse("55555555-5555-5555-5555-555555555555"), "CSE101", "Programming", 2.00m)
            ],
            CompletedPrerequisites = []
        };

        var decision = RegistrationRuleEngine.Evaluate(request);

        // Reporting one error at a time makes a bad day for the student.
        decision.Violations.Count(v => v.Code == RegistrationRuleCodes.PrerequisiteMissing)
            .Should().Be(2);
    }

    // ---- Credits -------------------------------------------------------
    [Fact]
    public void Evaluate_WhenCreditLimitExceeded_ShouldBlock()
    {
        var request = Valid() with { CurrentRegisteredCredits = 18m };

        var decision = RegistrationRuleEngine.Evaluate(request);

        decision.CanRegister.Should().BeFalse();
        HasCode(decision, RegistrationRuleCodes.ExceedsMaximumCredits).Should().BeTrue();
        decision.Violations.Single().Message.Should().Contain("21");
    }

    [Fact]
    public void Evaluate_WhenCreditLimitExactlyReached_ShouldAllow()
    {
        // Boundary: 15 + 3 == 18 must not be treated as exceeding.
        var request = Valid() with { CurrentRegisteredCredits = 15m };

        var decision = RegistrationRuleEngine.Evaluate(request);

        decision.CanRegister.Should().BeTrue();
        decision.ProjectedCredits.Should().Be(18m);
    }

    [Fact]
    public void Evaluate_WhenProbationStudentExceedsProbationLimit_ShouldBlock()
    {
        // A probation student may carry 12 credits, not the usual 18.
        var request = Valid() with
        {
            StudentStatus = StudentStatus.OnProbation,
            CurrentRegisteredCredits = 12m
        };

        var decision = RegistrationRuleEngine.Evaluate(request);

        decision.CanRegister.Should().BeFalse();
        HasCode(decision, RegistrationRuleCodes.ExceedsMaximumCredits).Should().BeTrue();
        decision.Violations.Single().Message.Should().Contain("probation");
    }

    [Fact]
    public void Evaluate_WhenProbationStudentWithinLimit_ShouldAllow()
    {
        var request = Valid() with
        {
            StudentStatus = StudentStatus.OnProbation,
            CurrentRegisteredCredits = 6m
        };

        RegistrationRuleEngine.Evaluate(request).CanRegister.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WhenAddingWouldStillBeBelowMinimum_ShouldAllow()
    {
        // Regression guard. Adding a course can only raise a student's load, so a minimum-load
        // rule on this path can never be satisfied — enforcing it here locks the student out
        // of the very registration needed to reach the minimum. The minimum belongs to drop,
        // which is the only operation that can take a student below it.
        var request = Valid() with
        {
            CurrentRegisteredCredits = 3m,
            CourseCredits = 3m,
            MinimumCredits = 9m
        };

        var decision = RegistrationRuleEngine.Evaluate(request);

        decision.CanRegister.Should().BeTrue();
        HasCode(decision, RegistrationRuleCodes.BelowMinimumCredits).Should().BeFalse();
    }

    [Fact]
    public void Evaluate_WhenFirstRegistrationFallsBelowMinimum_ShouldStillAllow()
    {
        // Regression guard: enforcing the minimum on a student's very first registration
        // deadlocks them, because every course is blocked and the minimum is unreachable.
        var request = Valid() with { CurrentRegisteredCredits = 0m, CourseCredits = 3m };

        var decision = RegistrationRuleEngine.Evaluate(request);

        decision.CanRegister.Should().BeTrue();
    }

    [Fact]
    public void Evaluate_ShouldStillEnforceTheMaximumWhenAdding()
    {
        // The counterpart to the guard above: the ceiling must keep working, otherwise the
        // fix would have removed credit control from registration entirely.
        var request = Valid() with
        {
            CurrentRegisteredCredits = 15m,
            CourseCredits = 3m,
            MaximumCredits = 15m
        };

        var decision = RegistrationRuleEngine.Evaluate(request);

        decision.CanRegister.Should().BeFalse();
        HasCode(decision, RegistrationRuleCodes.ExceedsMaximumCredits).Should().BeTrue();
    }

    // ---- Standing, window, capacity -------------------------------------
    [Theory]
    [InlineData(StudentStatus.Suspended)]
    [InlineData(StudentStatus.Withdrawn)]
    [InlineData(StudentStatus.Graduated)]
    public void Evaluate_WhenStudentStatusBlocksRegistration_ShouldDeny(StudentStatus status)
    {
        var decision = RegistrationRuleEngine.Evaluate(Valid() with { StudentStatus = status });

        decision.CanRegister.Should().BeFalse();
        HasCode(decision, RegistrationRuleCodes.IneligibleStatus).Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WhenRegistrationWindowClosed_ShouldBlock()
    {
        var decision = RegistrationRuleEngine.Evaluate(
            Valid() with { IsRegistrationWindowOpen = false });

        decision.CanRegister.Should().BeFalse();
        HasCode(decision, RegistrationRuleCodes.RegistrationClosed).Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WhenOfferingClosed_ShouldBlock()
    {
        var decision = RegistrationRuleEngine.Evaluate(Valid() with { OfferingIsOpen = false });

        decision.CanRegister.Should().BeFalse();
        HasCode(decision, RegistrationRuleCodes.OfferingNotOpen).Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WhenAlreadyRegistered_ShouldBlock()
    {
        var decision = RegistrationRuleEngine.Evaluate(Valid() with { AlreadyRegistered = true });

        decision.CanRegister.Should().BeFalse();
        HasCode(decision, RegistrationRuleCodes.AlreadyRegistered).Should().BeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Evaluate_WhenNoSeatsRemaining_ShouldBlock(int seats)
    {
        var decision = RegistrationRuleEngine.Evaluate(Valid() with { SeatsRemaining = seats });

        decision.CanRegister.Should().BeFalse();
        HasCode(decision, RegistrationRuleCodes.SectionFull).Should().BeTrue();
    }

    [Fact]
    public void Evaluate_WhenExactlyOneSeatRemaining_ShouldAllow()
    {
        // Boundary: the last seat is still a valid registration.
        RegistrationRuleEngine.Evaluate(Valid() with { SeatsRemaining = 1 })
            .CanRegister.Should().BeTrue();
    }

    // ---- Curriculum is advisory ----------------------------------------
    [Fact]
    public void Evaluate_WhenCourseOutsideCurriculum_ShouldWarnButAllow()
    {
        // Electives outside the program are legitimate, so this must not block.
        var decision = RegistrationRuleEngine.Evaluate(
            Valid() with { IsCourseInStudentCurriculum = false });

        decision.CanRegister.Should().BeTrue();
        decision.Warnings.Should().NotBeEmpty();
        decision.Warnings.First().Code.Should().Be(RegistrationRuleCodes.NotInCurriculum);
    }

    [Fact]
    public void Evaluate_WhenCourseScheduledForDifferentSemester_ShouldWarn()
    {
        var decision = RegistrationRuleEngine.Evaluate(Valid() with { CurriculumSemesterNumber = 6 });

        decision.CanRegister.Should().BeTrue();
        decision.Warnings.Should().ContainSingle(w => w.Code == RegistrationRuleCodes.NotInCurriculum);
    }

    // ---- Aggregation ---------------------------------------------------
    [Fact]
    public void Evaluate_WhenMultipleRulesFail_ShouldReportAllOfThem()
    {
        var decision = RegistrationRuleEngine.Evaluate(Valid() with
        {
            IsRegistrationWindowOpen = false,
            AlreadyRegistered = true,
            StudentStatus = StudentStatus.Suspended,
            SeatsRemaining = 0,
            CurrentRegisteredCredits = 18m
        });

        decision.CanRegister.Should().BeFalse();
        decision.Violations.Should().HaveCountGreaterThanOrEqualTo(5);
    }
}
