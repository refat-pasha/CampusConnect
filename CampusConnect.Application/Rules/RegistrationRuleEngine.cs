using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

namespace CampusConnect.Application.Rules;

/// <summary>Outcome of evaluating one registration attempt.</summary>
public sealed class RegistrationDecision
{
    public RegistrationDecision(bool canRegister, IReadOnlyList<Error> violations)
    {
        CanRegister = canRegister;
        Violations = violations;
    }

    /// <summary>True only when there are zero violations.</summary>
    public bool CanRegister { get; }

    /// <summary>
    /// Every rule that failed, not just the first. Making a student fix registration
    /// problems one message at a time is a poor experience.
    /// </summary>
    public IReadOnlyList<Error> Violations { get; }

    /// <summary>Advisory messages that do not block registration.</summary>
    public IReadOnlyList<Error> Warnings { get; init; } = [];

    public decimal ProjectedCredits { get; init; }

    public string DecisionSummary => CanRegister
        ? $"Eligible to register. Projected load: {ProjectedCredits:0.##} credits."
        : $"Registration blocked by {Violations.Count} rule(s).";
}
/// <summary>
/// The course registration rule engine.
/// </summary>
/// <remarks>
/// Deliberately pure: no database, no clock, no framework. Every input arrives as a plain
/// value, so each rule is unit-testable in isolation and the same engine can be reused for
/// pre-flight checks, bulk validation and the API. This is the phase's main test asset.
/// </remarks>
public static class RegistrationRuleEngine
{
    /// <summary>Evaluates every registration rule and returns all violations at once.</summary>
    public static RegistrationDecision Evaluate(RegistrationRequest request)
    {
        var violations = new List<Error>();
        var warnings = new List<Error>();

        // ---- 1. The offering itself must be open -------------------------
        if (!request.OfferingIsOpen)
        {
            violations.Add(Error.Rule(
                RegistrationRuleCodes.OfferingNotOpen,
                $"{request.CourseCode} is not open for registration."));
        }

        // ---- 2. The semester's registration window must be open ---------
        // The emergency override is already reflected in IsRegistrationWindowOpen, which
        // the service computes from Semester.IsRegistrationOpenOn(today).
        if (!request.IsRegistrationWindowOpen)
        {
            violations.Add(Error.Rule(
                RegistrationRuleCodes.RegistrationClosed,
                $"The registration window for {request.CourseCode} is not open."));
        }

        // ---- 3. Duplicate registration ----------------------------------
        if (request.AlreadyRegistered)
        {
            violations.Add(Error.Rule(
                RegistrationRuleCodes.AlreadyRegistered,
                $"You are already registered for {request.CourseCode}."));
        }

        // ---- 4. Academic standing ---------------------------------------
        // Suspended, withdrawn and graduated students cannot take courses.
        if (request.StudentStatus is not (StudentStatus.Active or StudentStatus.OnProbation))
        {
            violations.Add(Error.Rule(
                RegistrationRuleCodes.IneligibleStatus,
                $"Your academic status ({request.StudentStatus}) does not permit registration."));
        }

        EvaluatePrerequisites(request, violations);

        var projected = EvaluateCredits(request, violations);

        // ---- 7. Capacity -------------------------------------------------
        if (request.SeatsRemaining <= 0)
        {
            violations.Add(Error.Rule(
                RegistrationRuleCodes.SectionFull,
                $"{request.CourseCode} has no seats remaining."));
        }

        AddCurriculumWarnings(request, warnings);

        return new RegistrationDecision(violations.Count == 0, violations)
        {
            Warnings = warnings,
            ProjectedCredits = projected
        };
    }

    /// <summary>Returns the projected credit load after adding the course.</summary>
    private static decimal EvaluateCredits(RegistrationRequest request, List<Error> violations)
    {
        // On-probation students get a reduced ceiling, which is the point of probation.
        var maximum = request.StudentStatus == StudentStatus.OnProbation
            ? Math.Min(request.MaximumCredits, request.ProbationMaximumCredits)
            : request.MaximumCredits;

        var projected = request.CurrentRegisteredCredits + request.CourseCredits;

        if (projected > maximum)
        {
            violations.Add(Error.Rule(
                RegistrationRuleCodes.ExceedsMaximumCredits,
                $"Adding {request.CourseCredits:0.##} credits would bring your load to " +
                $"{projected:0.##}, exceeding the {maximum:0.##} credit limit" +
                (request.StudentStatus == StudentStatus.OnProbation
                    ? " for a student on academic probation."
                    : ".")));
        }

        // A minimum load is a constraint on a student's *completed* term, not on adding a
        // course. Adding can only raise the projected load, so it can never pull a student
        // below the minimum — enforcing it here would instead deadlock them: every course is
        // blocked until the minimum is met, and the minimum can only be met by adding one.
        //
        // The rule that genuinely belongs to add is the maximum above; the minimum is enforced
        // when dropping, in DropAsync.
        return projected;
    }
/// <summary>
    /// Checks every prerequisite, distinguishing "never taken" from "taken but graded too
    /// low". The second case needs a different remedy from the student, so it gets a
    /// distinct message rather than a generic failure.
    /// </summary>
    private static void EvaluatePrerequisites(RegistrationRequest request, List<Error> violations)
    {
        foreach (var requirement in request.Prerequisites)
        {
            var attempt = request.CompletedPrerequisites
                .FirstOrDefault(a => a.CourseId == requirement.CourseId);

            if (attempt is null)
            {
                violations.Add(Error.Rule(
                    RegistrationRuleCodes.PrerequisiteMissing,
                    $"Prerequisite course has not been completed: " +
                    $"{requirement.CourseCode} — {requirement.CourseTitle}."));

                continue;
            }

            if (!attempt.Passed)
            {
                violations.Add(Error.Rule(
                    RegistrationRuleCodes.PrerequisiteMissing,
                    $"Prerequisite not passed: {requirement.CourseCode}."));

                continue;
            }

            // Passing is not always enough: many programs demand a C or better.
            if (requirement.MinimumGradePoint > 0 && attempt.GradePoint < requirement.MinimumGradePoint)
            {
                violations.Add(Error.Rule(
                    RegistrationRuleCodes.PrerequisiteGradeTooLow,
                    $"A grade point of at least {requirement.MinimumGradePoint:0.00} is required " +
                    $"in {requirement.CourseCode}; you earned {attempt.GradePoint:0.00}."));
            }
        }
    }

    /// <summary>
    /// Curriculum mismatch is advisory, not blocking. Students legitimately take electives
    /// outside their own program, so a hard block here would prevent valid choices. The
    /// registrar can still review these warnings when checking enrolment.
    /// </summary>
    private static void AddCurriculumWarnings(RegistrationRequest request, List<Error> warnings)
    {
        if (!request.IsCourseInStudentCurriculum)
        {
            warnings.Add(Error.Rule(
                RegistrationRuleCodes.NotInCurriculum,
                $"{request.CourseCode} is not part of your program curriculum. " +
                "Registering may require approval."));

            return;
        }

        if (request.CurriculumSemesterNumber > 0 &&
            request.CurriculumSemesterNumber != request.SemesterNumber)
        {
            warnings.Add(Error.Rule(
                RegistrationRuleCodes.NotInCurriculum,
                $"{request.CourseCode} is normally taken in semester " +
                $"{request.CurriculumSemesterNumber}."));
        }
    }
}