namespace CampusConnect.Tests.Unit.Rules;

using CampusConnect.Application.Rules;
using FluentAssertions;

/// <summary>
/// Grading and CGPA. The boundaries matter most: a percentage that lands exactly on a band
/// edge must fall in the higher band, and a CGPA computed from floating point drifts enough
/// to change a letter grade.
/// </summary>
public class GradeCalculatorTests
{
    /// <summary>The seeded 4.0 scale, mirrored here so the tests are independent of the database.</summary>
    private static readonly GradeBandRule[] Scale =
    [
        new("A+", 80m, 101m, 4.00m, true),
        new("A",  75m, 80m,  3.75m, true),
        new("A-", 70m, 75m,  3.50m, true),
        new("B+", 65m, 70m,  3.25m, true),
        new("B",  60m, 65m,  3.00m, true),
        new("B-", 55m, 60m,  2.75m, true),
        new("C+", 50m, 55m,  2.50m, true),
        new("C",  45m, 50m,  2.00m, true),
        new("D",  40m, 45m,  1.00m, false),
        new("F",   0m, 40m,  0.00m, false)
    ];

    private static MarkComponents Marks(
        decimal attendance = 10m, decimal assignment = 10m,
        decimal midterm = 20m, decimal final = 60m) =>
        new(attendance, assignment, midterm, final, 10m, 10m, 20m, 60m);

    [Fact]
    public void Percentage_ForFullMarks_ShouldBeOneHundred()
        => GradeCalculator.Percentage(Marks()).Should().Be(100m);

    [Fact]
    public void Percentage_ForNoMarks_ShouldBeZero()
        => GradeCalculator.Percentage(Marks(0m, 0m, 0m, 0m)).Should().Be(0m);

    [Fact]
    public void Percentage_ShouldWeightEveryComponent()
    {
        // 9 + 8 + 15 + 45 = 77 of 100.
        GradeCalculator.Percentage(Marks(9m, 8m, 15m, 45m)).Should().Be(77m);
    }

    [Fact]
    public void Percentage_WhenTotalIsZero_ShouldBeZeroNotDivideByZero()
    {
        // A misconfigured scale must not throw or produce infinity.
        var misconfigured = new MarkComponents(0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m);

        GradeCalculator.Percentage(misconfigured).Should().Be(0m);
    }

    [Fact]
    public void Resolve_ExactlyOnABandBoundary_ShouldFallInTheHigherBand()
    {
        // 80 is the lower bound of A+, so it is an A+ and not an A. An exclusive lower
        // bound here would demote every student who scored exactly the cut-off.
        GradeCalculator.Resolve(80m, Scale)!.Letter.Should().Be("A+");
        GradeCalculator.Resolve(75m, Scale)!.Letter.Should().Be("A");
        GradeCalculator.Resolve(40m, Scale)!.Letter.Should().Be("D");
    }

    [Fact]
    public void Resolve_JustBelowABand_ShouldFallInTheLowerBand()
    {
        GradeCalculator.Resolve(79.99m, Scale)!.Letter.Should().Be("A");
        GradeCalculator.Resolve(39.99m, Scale)!.Letter.Should().Be("F");
    }

    [Fact]
    public void Resolve_BelowTheLowestBandFloor_ShouldNotBeAwardTheTopGrade()
    {
        // A scale whose lowest band starts above zero leaves low marks unmatched. The old
        // fallback returned the *highest* band for anything unmatched, so on this scale a
        // student scoring 10% was recorded as A+ / 4.00 and no fail could be entered at all.
        var scale = new List<GradeBandRule>
        {
            new("A+", 80m, 101m, 4.00m, true),
            new("A", 70m, 80m, 3.75m, true),
            new("F", 40m, 70m, 0.00m, false)
        };

        var below = GradeCalculator.Resolve(10m, scale)!;

        below.Letter.Should().Be("F");
        below.IsPass.Should().BeFalse("a mark under the lowest band must not pass");

        // The top end still needs its fallback: a scale whose top band excludes 100 must not
        // fail a student who scored full marks. That was the reason the fallback existed.
        GradeCalculator.Resolve(100m, scale)!.Letter.Should().Be("A+");
    }

    [Fact]
    public void Resolve_ForTopBand_ShouldAssignTheHighestGrade()
    {
        GradeCalculator.Resolve(100m, Scale)!.Letter.Should().Be("A+");
        GradeCalculator.Resolve(100m, Scale)!.GradePoint.Should().Be(4.00m);
    }

    [Fact]
    public void Resolve_ForFailingRange_ShouldNotPass()
    {
        var failing = GradeCalculator.Resolve(35m, Scale)!;

        failing.Letter.Should().Be("F");
        failing.IsPass.Should().BeFalse();
    }

    [Fact]
    public void Resolve_WithNoBands_ShouldBeNull()
        => GradeCalculator.Resolve(80m, []).Should().BeNull();

    [Fact]
    public void Resolve_WhenTopBandExcludesFullMarks_ShouldStillAwardTheHighestBand()
    {
        // A scale whose top band stops at 100 exclusive would silently fail a perfect
        // scorer. The fallback must not punish them.
        var broken = new GradeBandRule[] { new("A", 0m, 100m, 4m, true) };

        GradeCalculator.Resolve(100m, broken)!.Letter.Should().Be("A");
    }

    [Fact]
    public void Resolve_ShouldRoundBeforeMatching()
    {
        // 79.996 displays as 80.00, so it must grade as an A+ too.
        GradeCalculator.Resolve(79.996m, Scale)!.Letter.Should().Be("A+");
    }

    [Fact]
    public void Gpa_ShouldWeightByCredits()
    {
        // A 3-credit A+ (4.0) and a 1-credit F (0.0) is 12/4 = 3.00, not 2.00.
        var grades = new[] { new WeightedGrade(3m, 4.00m), new WeightedGrade(1m, 0.00m) };

        GradeCalculator.GradePointAverage(grades).Should().Be(3.00m);
    }

    [Fact]
    public void Gpa_WithNoResults_ShouldBeNullNotZero()
    {
        // "No results yet" is not "an average of zero", and a student must not see 0.00.
        GradeCalculator.GradePointAverage([]).Should().BeNull();
    }

    [Fact]
    public void Gpa_WhenEveryCourseHasZeroCredits_ShouldBeNull()
    {
        var grades = new[] { new WeightedGrade(0m, 4m), new WeightedGrade(0m, 3m) };

        GradeCalculator.GradePointAverage(grades).Should().BeNull();
    }

    [Fact]
    public void Gpa_ForIdenticalGradePoints_ShouldBeExact()
    {
        var grades = new[] { new WeightedGrade(3m, 3.75m), new WeightedGrade(3m, 3.75m) };

        GradeCalculator.GradePointAverage(grades).Should().Be(3.75m);
    }

    [Fact]
    public void Gpa_ShouldRoundToTwoPlaces()
    {
        // 3.7*3 + 3.8*3 = 22.5 over 6 = 3.75 exactly; this guards against drift.
        var grades = new[] { new WeightedGrade(3m, 3.70m), new WeightedGrade(3m, 3.80m) };

        GradeCalculator.GradePointAverage(grades).Should().Be(3.75m);
    }

    [Fact]
    public void EarnedCredits_ShouldCountOnlyPassedCourses()
    {
        var grades = new[] { new WeightedGrade(3m, 4m), new WeightedGrade(3m, 0m) };

        GradeCalculator.EarnedCredits(grades, [true, false]).Should().Be(3m);
    }

    [Fact]
    public void EarnedCredits_WithMismatchedLists_ShouldThrow()
    {
        // A silently misaligned pair would under- or over-report earned credits.
        var grades = new[] { new WeightedGrade(3m, 4m) };

        var act = () => GradeCalculator.EarnedCredits(grades, [true, false]);

        act.Should().Throw<ArgumentException>();
    }
}
