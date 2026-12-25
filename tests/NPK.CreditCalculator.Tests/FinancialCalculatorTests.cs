using NPK.CreditCalculator.Core;
using Xunit;

namespace NPK.CreditCalculator.Tests;

public class FinancialCalculatorTests
{
    [Fact]
    public void Annuity_KnownExample_ReturnsExpectedValues()
    {
        var result = FinancialCalculator.Calculate(500_000m, 36, 19.9m, 19.9m, PaymentType.Annuity);

        Assert.Equal(18_556.33m, result.MonthlyPaymentMin);
        Assert.Equal(18_556.33m, result.MonthlyPaymentMax);
        Assert.Equal(668_027.88m, result.TotalPaidMin);
        Assert.Equal(168_027.88m, result.OverpaymentMin);
        Assert.Equal(result.MonthlyPaymentMin, result.FirstPaymentMin);
        Assert.Equal(result.MonthlyPaymentMin, result.LastPaymentMin);
        Assert.Empty(result.Schedule);
    }

    [Fact]
    public void Differentiated_KnownExample_ReturnsExpectedValues()
    {
        var result = FinancialCalculator.Calculate(120_000m, 12, 12m, 12m, PaymentType.Differentiated);

        Assert.Equal(11_200m, result.FirstPaymentMin);
        Assert.Equal(10_100m, result.LastPaymentMin);
        Assert.Equal(7_800m, result.OverpaymentMin);
        Assert.Equal(127_800m, result.TotalPaidMin);
        Assert.True(result.IsDifferentiated);
    }

    [Fact]
    public void Annuity_ZeroRate_DividesAmountEvenly()
    {
        var result = FinancialCalculator.Calculate(120_000m, 12, 0m, 0m, PaymentType.Annuity);

        Assert.Equal(10_000m, result.MonthlyPaymentMin);
        Assert.Equal(0m, result.OverpaymentMin);
        Assert.Equal(120_000m, result.TotalPaidMin);
    }

    [Fact]
    public void Differentiated_ZeroRate_HasNoOverpayment()
    {
        var result = FinancialCalculator.Calculate(120_000m, 12, 0m, 0m, PaymentType.Differentiated);

        Assert.Equal(10_000m, result.FirstPaymentMin);
        Assert.Equal(10_000m, result.LastPaymentMin);
        Assert.Equal(0m, result.OverpaymentMin);
    }

    [Fact]
    public void RateRange_MinRateIsCheaperThanMaxRate()
    {
        var result = FinancialCalculator.Calculate(500_000m, 36, 18.5m, 24.9m, PaymentType.Annuity);

        Assert.Equal(18_201.86m, result.MonthlyPaymentMin);
        Assert.Equal(19_853.48m, result.MonthlyPaymentMax);
        Assert.True(result.OverpaymentMin < result.OverpaymentMax);
        Assert.True(result.TotalPaidMin < result.TotalPaidMax);
        Assert.True(result.TotalCostMin < result.TotalCostMax);
    }

    [Fact]
    public void Commission_IsAddedToTotalCostOnly()
    {
        var result = FinancialCalculator.Calculate(500_000m, 36, 19.9m, 19.9m, PaymentType.Annuity, 1.5m);

        Assert.Equal(7_500m, result.CommissionAmount);
        Assert.Equal(168_027.88m, result.OverpaymentMin);
        Assert.Equal(175_527.88m, result.TotalCostMin);
        Assert.Equal(result.TotalCostMin, result.TotalCostMax);
    }

    [Fact]
    public void ZeroCommission_ProducesZeroCommissionAmount()
    {
        var result = FinancialCalculator.Calculate(500_000m, 36, 19.9m, 19.9m, PaymentType.Annuity, 0m);
        Assert.Equal(0m, result.CommissionAmount);
        Assert.Equal(result.OverpaymentMin, result.TotalCostMin);
    }

    [Fact]
    public void AnnuitySchedule_HasAllMonthsAndClosesDebt()
    {
        var result = FinancialCalculator.Calculate(500_000m, 36, 19.9m, 19.9m, PaymentType.Annuity, buildSchedules: true);

        Assert.Equal(36, result.Schedule.Count);
        Assert.Equal(1, result.Schedule[0].Month);
        Assert.Equal(36, result.Schedule[^1].Month);
        Assert.Equal(0m, result.Schedule[^1].RemainingDebt);
        Assert.True(result.Schedule[0].InterestPart > result.Schedule[^1].InterestPart);
        Assert.True(result.Schedule[0].PrincipalPart < result.Schedule[^1].PrincipalPart);
        Assert.Equal(500_000m, result.Schedule.Sum(r => r.PrincipalPart), 2);
    }

    [Fact]
    public void DifferentiatedSchedule_PaymentsDecreaseAndDebtCloses()
    {
        var result = FinancialCalculator.Calculate(300_000m, 24, 15m, 15m, PaymentType.Differentiated, buildSchedules: true);

        Assert.Equal(24, result.Schedule.Count);
        Assert.Equal(0m, result.Schedule[^1].RemainingDebt);
        Assert.Equal(300_000m, result.Schedule.Sum(r => r.PrincipalPart), 2);
        for (var i = 1; i < result.Schedule.Count; i++)
            Assert.True(result.Schedule[i].Payment <= result.Schedule[i - 1].Payment);
        Assert.Equal(result.FirstPaymentMin, result.Schedule[0].Payment);
        Assert.Equal(result.LastPaymentMin, result.Schedule[^1].Payment);
    }

    [Fact]
    public void Schedule_ForRange_BuildsSchedulesForBothRates()
    {
        var result = FinancialCalculator.Calculate(200_000m, 12, 10m, 20m, PaymentType.Annuity, buildSchedules: true);

        Assert.Equal(12, result.Schedule.Count);
        Assert.Equal(12, result.ScheduleAtMaxRate.Count);
        Assert.True(result.ScheduleAtMaxRate[0].InterestPart > result.Schedule[0].InterestPart);
    }

    [Theory]
    [InlineData(9_999, 12, 10, 10, 0)]
    [InlineData(50_000_001, 12, 10, 10, 0)]
    [InlineData(100_000, 0, 10, 10, 0)]
    [InlineData(100_000, 361, 10, 10, 0)]
    [InlineData(100_000, 12, -1, 10, 0)]
    [InlineData(100_000, 12, 10, 101, 0)]
    [InlineData(100_000, 12, 20, 10, 0)]
    [InlineData(100_000, 12, 10, 10, -1)]
    [InlineData(100_000, 12, 10, 10, 101)]
    public void Calculate_InvalidParameters_ThrowsValidationException(
        decimal amount, int months, decimal rateMin, decimal rateMax, decimal commission)
    {
        Assert.Throws<ValidationException>(() =>
            FinancialCalculator.Calculate(amount, months, rateMin, rateMax, PaymentType.Annuity, commission));
    }

    [Fact]
    public void BoundaryValues_AreAccepted()
    {
        var result = FinancialCalculator.Calculate(10_000m, 1, 0m, 100m, PaymentType.Annuity, 100m);
        Assert.Equal(10_000m, result.CommissionAmount);
        Assert.True(result.MonthlyPaymentMax > 0);
    }

    [Fact]
    public void AnnuityPayment_ZeroOrNegativeArguments_Throws()
    {
        Assert.Throws<ValidationException>(() => FinancialCalculator.AnnuityPayment(0m, 0.01m, 12));
        Assert.Throws<ValidationException>(() => FinancialCalculator.AnnuityPayment(1000m, 0.01m, 0));
    }

    [Fact]
    public void LargeAmount_CalculationStaysPositiveAndConsistent()
    {
        var result = FinancialCalculator.Calculate(50_000_000m, 360, 6m, 6m, PaymentType.Annuity);
        Assert.True(result.MonthlyPaymentMin > 0);
        Assert.True(result.TotalPaidMin > result.Amount);
        Assert.Equal(result.TotalPaidMin - result.Amount, result.OverpaymentMin);
    }
}
