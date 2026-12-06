namespace CampusConnect.Domain.Entities.Academics;

using CampusConnect.Domain.Common;

/// <summary>
/// A configurable set of grade bands. Stored in the database rather than hardcoded so the
/// registrar can change the grading policy without a code change or redeploy.
/// </summary>
/// <remarks>
/// Exactly one scale per institution should be active at a time; results record the scale
/// they were graded against, so changing the scale later never retroactively rewrites
/// published transcripts.
/// </remarks>
public class GradeScale : SoftDeletableEntity
{
    public string Name { get; set; } = null!;

    /// <summary>Only one active scale at a time; results reference which one applied.</summary>
    public bool IsActive { get; set; }

    /// <summary>Effective from this date. Results before it keep their original scale.</summary>
    public DateOnly EffectiveFrom { get; set; }

    public ICollection<GradeBand> Bands { get; set; } = new List<GradeBand>();
}

/// <summary>
/// One band of a <see cref="GradeScale"/>: a percentage range mapped to a letter and points.
/// </summary>
public class GradeBand : SoftDeletableEntity
{
    public Guid GradeScaleId { get; set; }

    public string Letter { get; set; } = null!;

    /// <summary>Inclusive lower bound, as a percentage 0-100.</summary>
    public decimal MinPercentage { get; set; }

    /// <summary>
    /// Exclusive upper bound. The highest band uses 100 so the range is not open-ended,
    /// which keeps every band a simple ">= min and < max" comparison.
    /// </summary>
    public decimal MaxPercentage { get; set; }

    /// <summary>Grade points this band awards, e.g. 3.75 for an A.</summary>
    public decimal GradePoint { get; set; }

    /// <summary>True when this band carries earned credits. A fail does not.</summary>
    public bool IsPass { get; set; }

    public int SortOrder { get; set; }

    public GradeScale GradeScale { get; set; } = null!;

    /// <summary>Whether a percentage falls inside this band, lower bound inclusive.</summary>
    public bool Contains(decimal percentage)
        => percentage >= MinPercentage && percentage < MaxPercentage;
}