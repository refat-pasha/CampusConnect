namespace CampusConnect.Domain.Entities.Academics;

using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

/// <summary>
/// One student's final result for one course offering: component marks, the resulting grade,
/// and the published state.
/// </summary>
/// <remarks>
/// Component marks (attendance, assignment, midterm, final) are stored individually rather
/// than only as a total. The weighting is configurable, so keeping the parts means a weight
/// change can be recalculated without re-entering anything a teacher already typed.
/// </remarks>
public class CourseResult : SoftDeletableEntity
{
    public Guid OfferingId { get; set; }

    public Guid StudentId { get; set; }

    // Component marks. Decimal throughout: a CGPA computed from floating point drifts.
    public decimal AttendanceMarks { get; set; }

    public decimal AssignmentMarks { get; set; }

    public decimal MidtermMarks { get; set; }

    public decimal FinalMarks { get; set; }

    // Out of marks for each component. Kept as a snapshot so changing a component's maximum
    // later cannot retroactively change a published result.
    public decimal AttendanceOutOf { get; set; } = 10m;

    public decimal AssignmentOutOf { get; set; } = 10m;

    public decimal MidtermOutOf { get; set; } = 20m;

    public decimal FinalOutOf { get; set; } = 60m;

    /// <summary>Percentage achieved, computed on save from the components above.</summary>
    public decimal TotalPercentage { get; set; }

    public string? LetterGrade { get; set; }

    public decimal? GradePoint { get; set; }

    /// <summary>Scale these marks were graded against, so a later scale change is harmless.</summary>
    public Guid? GradeScaleId { get; set; }

    public ResultStatus Status { get; set; } = ResultStatus.Pending;

    public bool IsPublished { get; set; }

    public DateTime? PublishedAt { get; set; }

    public Guid? PublishedBy { get; set; }

    public string? Remarks { get; set; }

    // Navigation
    public CourseOffering Offering { get; set; } = null!;

    public People.Student Student { get; set; } = null!;

    public GradeScale? GradeScale { get; set; } = null!;

    /// <summary>
    /// Total marks obtainable across every component. Null-returning zero is avoided here so a
    /// misconfigured scale surfaces as an explicit division guard in the calculator.
    /// </summary>
    public decimal TotalOutOf => AttendanceOutOf + AssignmentOutOf + MidtermOutOf + FinalOutOf;

    /// <summary>
    /// Marks actually earned across every component. Clamped at zero so a negative component
    /// cannot drag the total below the floor.
    /// </summary>
    public decimal MarksEarned =>
        Math.Max(0m, AttendanceMarks + AssignmentMarks + MidtermMarks + FinalMarks);
}