namespace CampusConnect.Tests.Unit.Rules;

using CampusConnect.Application.Rules;
using CampusConnect.Domain.Enums;
using FluentAssertions;

/// <summary>
/// Attendance percentage and standing rules. The edge cases carry the real risk: an
/// unrecorded course must not read as zero attendance, and an excused absence must not
/// push a student below the bar for a reason the institution has approved.
/// </summary>
public class AttendanceCalculatorTests
{
    private const decimal Minimum = 75m;

    [Fact]
    public void Percentage_WhenAllAttended_ShouldBeOneHundred()
        => AttendanceCalculator.Percentage(new AttendanceCounts(10, 10, 0, 0, 0))
            .Should().Be(100m);

    [Fact]
    public void Percentage_WhenNoneAttended_ShouldBeZero()
        => AttendanceCalculator.Percentage(new AttendanceCounts(10, 0, 10, 0, 0))
            .Should().Be(0m);

    [Fact]
    public void Percentage_WhenLate_ShouldCountAsAttended()
    {
        // Eight present and two late is full attendance, not 80%.
        AttendanceCalculator.Percentage(new AttendanceCounts(10, 8, 0, 2, 0))
            .Should().Be(100m);
    }

    [Fact]
    public void Percentage_WhenExcused_ShouldExcludeThemFromDenominator()
    {
        // Seven attended, one absent, two excused. Counting the excused would give
        // 7/10 = 70% (below the bar) when the correct answer is 7/8 = 87.5%.
        var percentage = AttendanceCalculator.Percentage(
            new AttendanceCounts(10, 7, 1, 0, 2));

        percentage.Should().Be(87.5m);
    }

    [Fact]
    public void Percentage_WhenNoSessionsHeld_ShouldBeOneHundredNotZero()
    {
        // "No data yet" is not "never attended". Reporting 0% here would put every student
        // into a critical warning during the first week of term.
        AttendanceCalculator.Percentage(new AttendanceCounts(0, 0, 0, 0, 0))
            .Should().Be(100m);
    }

    [Fact]
    public void Percentage_WhenOnlyExcused_ShouldBeOneHundred()
    {
        // Every class was excused, so nothing counts against the student.
        AttendanceCalculator.Percentage(new AttendanceCounts(3, 0, 0, 0, 3))
            .Should().Be(100m);
    }

    [Fact]
    public void Percentage_ShouldRoundToTwoPlacesAwayFromZero()
    {
        // 29/32 = 90.625%, which must render as 90.63 and never 90.62.
        AttendanceCalculator.Percentage(new AttendanceCounts(32, 29, 3, 0, 0))
            .Should().Be(90.63m);
    }

    [Fact]
    public void Percentage_ForOneThird_ShouldBeExact()
        => AttendanceCalculator.Percentage(new AttendanceCounts(3, 1, 2, 0, 0))
            .Should().Be(33.33m);

    [Fact]
    public void Standing_WhenNoSessions_ShouldBeUndetermined()
        => AttendanceCalculator.Standing(percentage: 100m, countableSessions: 0, Minimum)
            .Should().Be(AttendanceStanding.Undetermined);

    [Fact]
    public void Standing_WhenExactlyAtMinimum_ShouldBeSafe()
    {
        // Sitting exactly on the requirement is compliant. A strict > comparison would
        // wrongly flag a student who has precisely met the bar.
        AttendanceCalculator.Standing(percentage: 75m, countableSessions: 20, Minimum)
            .Should().Be(AttendanceStanding.Safe);
    }

    [Fact]
    public void Standing_WhenBelowMinimumButAboveEightyPercent_ShouldBeAtRisk()
        => AttendanceCalculator.Standing(percentage: 70m, countableSessions: 20, Minimum)
            .Should().Be(AttendanceStanding.AtRisk);

    [Fact]
    public void Standing_WhenFarBelowMinimum_ShouldBeCritical()
        => AttendanceCalculator.Standing(percentage: 45m, countableSessions: 20, Minimum)
            .Should().Be(AttendanceStanding.Critical);

    [Theory]
    [InlineData(9, 1, AttendanceStanding.Safe, "above the required minimum")]
    [InlineData(7, 3, AttendanceStanding.AtRisk, "below the required minimum")]
    [InlineData(4, 6, AttendanceStanding.Critical, "critically low")]
    public void Evaluate_ShouldExplainTheStanding(
        int attended,
        int absent,
        AttendanceStanding expected,
        string fragment)
    {
        var summary = AttendanceCalculator.Evaluate(
            new AttendanceCounts(10, attended, absent, 0, 0), Minimum);

        summary.Standing.Should().Be(expected);
        summary.Message.Should().Contain(fragment);
    }

    [Fact]
    public void Evaluate_WithNoSessions_ShouldSayNoClassesHeldYet()
    {
        var summary = AttendanceCalculator.Evaluate(new AttendanceCounts(0, 0, 0, 0, 0), Minimum);

        summary.Percentage.Should().Be(100m);
        summary.Standing.Should().Be(AttendanceStanding.Undetermined);
        summary.Message.Should().Contain("No classes held yet");
    }

    [Fact]
    public void Evaluate_ShouldCarryEveryCountThrough()
    {
        var summary = AttendanceCalculator.Evaluate(
            new AttendanceCounts(10, 6, 2, 1, 1), Minimum);

        summary.Held.Should().Be(10);
        summary.Attended.Should().Be(6);
        summary.Absent.Should().Be(2);
        summary.Late.Should().Be(1);
        summary.Excused.Should().Be(1);

        // 9 countable (10 held minus 1 excused). Late counts as attended, so 6 present + 1 late
        // = 7 of 9 = 77.78%, which clears the 75% bar.
        summary.CountedSessions.Should().Be(9);
        summary.Percentage.Should().Be(77.78m);
        summary.Standing.Should().Be(AttendanceStanding.Safe);
    }

    [Fact]
    public void CountableSessions_ShouldSubtractOnlyExcused()
    {
        AttendanceCalculator.CountableSessions(new AttendanceCounts(10, 6, 2, 1, 1))
            .Should().Be(9);

        AttendanceCalculator.CountableSessions(new AttendanceCounts(10, 10, 0, 0, 0))
            .Should().Be(10);
    }
}
