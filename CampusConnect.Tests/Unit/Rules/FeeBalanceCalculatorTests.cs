namespace CampusConnect.Tests.Unit.Rules;

using CampusConnect.Application.Rules;
using CampusConnect.Domain.Enums;
using FluentAssertions;

/// <summary>
/// Fee arithmetic. The roadmap's worked example is the anchor: 50,000 − 5,000 − 20,000 must
/// leave 25,000 outstanding and PartiallyPaid. The rejection cases matter as much, because
/// overpayment and a negative balance are both ways to lose money quietly.
/// </summary>
public class FeeBalanceCalculatorTests
{
    private static readonly DateOnly Today = new(2026, 10, 10);
    private static readonly DateOnly Due = Today.AddDays(30);
    private static readonly DateOnly PastDue = Today.AddDays(-10);

    private static FeeAmounts Amounts(
        decimal total = 50_000m,
        decimal discount = 5_000m,
        decimal paid = 20_000m) => new(total, discount, paid);

    [Fact]
    public void Balance_ShouldFollowTheRoadmapExample()
    {
        // 50,000 − 5,000 discount − 20,000 paid = 25,000.
        FeeBalanceCalculator.Balance(50_000m, 5_000m, 20_000m).Should().Be(25_000m);
    }

    [Fact]
    public void StatusFor_ShouldReportPartiallyPaidOnTheRoadmapExample()
    {
        FeeBalanceCalculator.StatusFor(50_000m, 5_000m, 20_000m)
            .Should().Be(FeeStatus.PartiallyPaid);
    }

    [Theory]
    [InlineData(0, 0, FeeStatus.Unpaid)]
    [InlineData(45_000, 0, FeeStatus.PartiallyPaid)]
    [InlineData(45_000, 45_000, FeeStatus.Paid)]
    [InlineData(50_000, 50_000, FeeStatus.Waived)]
    public void StatusFor_ShouldDeriveStatusFromTheMoney(
        decimal paid, decimal discount, FeeStatus expected)
    {
        FeeBalanceCalculator.StatusFor(50_000m, discount, paid).Should().Be(expected);
    }

    [Fact]
    public void Balance_WhenOverpaid_ShouldFloorAtZeroRatherThanGoNegative()
    {
        // A negative balance would read as "the university owes the student". A refund is a
        // separate transaction with its own approval, not an artefact of arithmetic.
        FeeBalanceCalculator.Balance(50_000m, 0m, 60_000m).Should().Be(0m);
    }

    [Fact]
    public void Evaluate_ShouldFlagOverdueOnlyWhileSomethingIsOwed()
    {
        // A settled sheet that was due last week is not "overdue"; there is nothing to chase.
        var settled = FeeBalanceCalculator.Evaluate(Amounts(paid: 45_000m), PastDue, Today);
        settled.IsOverdue.Should().BeFalse();

        var owing = FeeBalanceCalculator.Evaluate(Amounts(), PastDue, Today);
        owing.IsOverdue.Should().BeTrue();
        owing.Balance.Should().Be(25_000m);
    }

    [Fact]
    public void EvaluatePayment_WhenExactlyTheBalance_ShouldBeAccepted()
    {
        // The boundary must be inclusive, or a student can never pay off a sheet exactly.
        var result = FeeBalanceCalculator.EvaluatePayment(Amounts(), 25_000m, Due, Today);

        result.IsValid.Should().BeTrue();
        result.Balance.Should().Be(0m);
        result.Status.Should().Be(FeeStatus.Paid);
    }

    [Fact]
    public void EvaluatePayment_WhenOverpaying_ShouldRejectRatherThanClamp()
    {
        // Clamping a 60,000 payment to the 25,000 balance loses 35,000 with no record.
        var result = FeeBalanceCalculator.EvaluatePayment(Amounts(), 60_000m, Due, Today);

        result.IsValid.Should().BeFalse();
        result.Violations.Should()
            .ContainSingle(v => v.Code == FeeRuleCodes.PaymentExceedsBalance);
        result.Balance.Should().Be(25_000m);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void EvaluatePayment_WhenNotPositive_ShouldReject(decimal amount)
    {
        var result = FeeBalanceCalculator.EvaluatePayment(Amounts(), amount, Due, Today);

        result.IsValid.Should().BeFalse();
        result.Violations.Should()
            .ContainSingle(v => v.Code == FeeRuleCodes.PaymentNotPositive);
    }

    [Fact]
    public void EvaluatePayment_WhenNothingOutstanding_ShouldReject()
    {
        var result = FeeBalanceCalculator.EvaluatePayment(
            Amounts(paid: 45_000m), 1_000m, Due, Today);

        result.IsValid.Should().BeFalse();
        result.Violations.Should()
            .ContainSingle(v => v.Code == FeeRuleCodes.NothingOutstanding);
    }

    [Fact]
    public void EvaluatePayment_WhenSheetIsCancelled_ShouldReject()
    {
        var result = FeeBalanceCalculator.EvaluatePayment(
            Amounts(), 1_000m, Due, Today, FeeStatus.Cancelled);

        result.IsValid.Should().BeFalse();
    }
    [Fact]
    public void AwardFor_WithAPercentage_ShouldApplyToTuitionPortionOnly()
    {
        // 25% of 40,000 tuition, not 25% of the 50,000 sheet. Waiving lab and exam fees with
        // a merit bursary would lose the university money the bursary was never meant to fund.
        var award = FeeBalanceCalculator.AwardFor(
            ScholarshipType.TuitionPercentage, 0m, 25m, null, 40_000m, 50_000m);

        award.Should().Be(10_000m);
    }

    [Fact]
    public void AwardFor_ShouldRespectTheCap()
    {
        FeeBalanceCalculator.AwardFor(
            ScholarshipType.TuitionPercentage, 0m, 50m, 15_000m, 40_000m, 50_000m)
            .Should().Be(15_000m);
    }

    [Fact]
    public void AwardFor_AsAFullWaiver_ShouldCoverTheWholeSheet()
    {
        FeeBalanceCalculator.AwardFor(
            ScholarshipType.FullWaiver, 0m, 0m, null, 40_000m, 50_000m)
            .Should().Be(50_000m);
    }

    [Fact]
    public void EvaluateScholarship_ShouldNotDiscountPastWhatIsLeft()
    {
        // A second bursary on an almost-settled sheet may only waive what remains.
        var (award, violations) = FeeBalanceCalculator.EvaluateScholarship(
            ScholarshipType.Amount, 10_000m, 0m, null, 40_000m, 50_000m, 45_000m);

        violations.Should().BeEmpty();
        award.Should().Be(5_000m);
    }

    [Fact]
    public void EvaluateScholarship_ShouldCapAtTheUnpaidRemainder_NotTheUndiscountedTotal()
    {
        // 50,000 sheet, nothing discounted, 20,000 already paid: only 30,000 is still owed.
        // Capping at total - discounted (50,000) let a 40,000 bursary through in full, and the
        // 10,000 excess was swallowed by the zero floor on the balance — the sheet read as
        // fully Paid and the institution owed the student money with no record of it.
        var (award, violations) = FeeBalanceCalculator.EvaluateScholarship(
            ScholarshipType.Amount, 40_000m, 0m, null, 40_000m, 50_000m,
            alreadyDiscounted: 0m, alreadyPaid: 20_000m);

        violations.Should().BeEmpty();
        award.Should().Be(30_000m, "a bursary cannot discount money the student has already paid");
    }

    [Fact]
    public void EvaluateScholarship_WhenEverythingIsAlreadyPaid_ShouldReject()
    {
        var (award, violations) = FeeBalanceCalculator.EvaluateScholarship(
            ScholarshipType.Amount, 5_000m, 0m, null, 40_000m, 50_000m,
            alreadyDiscounted: 0m, alreadyPaid: 50_000m);

        award.Should().Be(0m);
        violations.Should().ContainSingle(v => v.Code == FeeRuleCodes.NothingOutstanding);
    }

    [Fact]
    public void EvaluateScholarship_WhenFullyDiscounted_ShouldReject()
    {
        var (award, violations) = FeeBalanceCalculator.EvaluateScholarship(
            ScholarshipType.Amount, 5_000m, 0m, null, 40_000m, 50_000m, 50_000m);

        award.Should().Be(0m);
        violations.Should().ContainSingle(v => v.Code == FeeRuleCodes.NothingOutstanding);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    [InlineData(-5)]
    public void EvaluateScholarship_WithAnOutOfRangePercentage_ShouldReject(double percentage)
    {
        var (award, violations) = FeeBalanceCalculator.EvaluateScholarship(
            ScholarshipType.TuitionPercentage, 0m, (decimal)percentage, null, 40_000m, 50_000m, 0m);

        award.Should().Be(0m);
        violations.Should().ContainSingle(v => v.Code == FeeRuleCodes.ScholarshipPercentageTooHigh);
    }
}
