using CreditCalculator.Core;
using Xunit;

namespace CreditCalculator.Tests;

public class FinancialCalculatorTests
{
    [Fact]
    public void Annuity_KnownExample_ReturnsExpectedValues()
    {
        var result = FinancialCalculator.Calculate(500_000m, 36, 19.9m, 19.9m, PaymentType.Annuity);

        Assert.Equal(18_556.33m, result.MonthlyPaymentMin);
        Assert.Equal(668_027.88m, result.TotalPaidMin);
        Assert.Equal(168_027.88m, result.OverpaymentMin);
        Assert.Equal(result.MonthlyPaymentMin, result.FirstPaymentMin);
        Assert.Equal(result.MonthlyPaymentMin, result.LastPaymentMin);
    }

    [Fact]
    public void Differentiated_KnownExample_ReturnsExpectedValues()
    {
        var result = FinancialCalculator.Calculate(120_000m, 12, 12m, 12m, PaymentType.Differentiated);

        Assert.Equal(11_200m, result.FirstPaymentMin);
        Assert.Equal(10_100m, result.LastPaymentMin);
        Assert.Equal(7_800m, result.OverpaymentMin);
        Assert.Equal(127_800m, result.TotalPaidMin);
    }

    [Fact]
    public void ZeroRate_AnnuityAndDifferentiated_HaveNoOverpayment()
    {
        var annuity = FinancialCalculator.Calculate(120_000m, 12, 0m, 0m, PaymentType.Annuity);
        var differentiated = FinancialCalculator.Calculate(120_000m, 12, 0m, 0m, PaymentType.Differentiated);

        Assert.Equal(10_000m, annuity.MonthlyPaymentMin);
        Assert.Equal(0m, annuity.OverpaymentMin);
        Assert.Equal(10_000m, differentiated.FirstPaymentMin);
        Assert.Equal(0m, differentiated.OverpaymentMin);
    }

    [Fact]
    public void RateRange_MinRateIsCheaperThanMaxRate()
    {
        var result = FinancialCalculator.Calculate(500_000m, 36, 18.5m, 24.9m, PaymentType.Annuity);

        Assert.Equal(18_201.86m, result.MonthlyPaymentMin);
        Assert.Equal(19_853.48m, result.MonthlyPaymentMax);
        Assert.True(result.OverpaymentMin < result.OverpaymentMax);
        Assert.True(result.TotalCostMin < result.TotalCostMax);
    }

    [Fact]
    public void Commission_IsAddedToTotalCostOnly()
    {
        var result = FinancialCalculator.Calculate(500_000m, 36, 19.9m, 19.9m, PaymentType.Annuity, 1.5m);

        Assert.Equal(7_500m, result.CommissionAmount);
        Assert.Equal(168_027.88m, result.OverpaymentMin);
        Assert.Equal(175_527.88m, result.TotalCostMin);
    }

    [Fact]
    public void AnnuitySchedule_ClosesDebtAndDecreasesInterest()
    {
        var result = FinancialCalculator.Calculate(500_000m, 36, 19.9m, 19.9m, PaymentType.Annuity, buildSchedules: true);

        Assert.Equal(36, result.Schedule.Count);
        Assert.Equal(0m, result.Schedule[^1].RemainingDebt);
        Assert.True(result.Schedule[0].InterestPart > result.Schedule[^1].InterestPart);
        Assert.Equal(500_000m, result.Schedule.Sum(r => r.PrincipalPart), 2);
    }

    [Fact]
    public void DifferentiatedSchedule_PaymentsDecreaseAndDebtCloses()
    {
        var result = FinancialCalculator.Calculate(300_000m, 24, 15m, 15m, PaymentType.Differentiated, buildSchedules: true);

        Assert.Equal(24, result.Schedule.Count);
        Assert.Equal(0m, result.Schedule[^1].RemainingDebt);
        Assert.Equal(300_000m, result.Schedule.Sum(r => r.PrincipalPart), 2);
        Assert.True(result.Schedule[^1].Payment <= result.Schedule[0].Payment);
    }

    [Fact]
    public void Calculate_InvalidParameters_ThrowsValidationException()
    {
        var invalid = new (decimal amount, int months, decimal min, decimal max, decimal commission)[]
        {
            (9_999m, 12, 10m, 10m, 0m),
            (50_000_001m, 12, 10m, 10m, 0m),
            (100_000m, 0, 10m, 10m, 0m),
            (100_000m, 361, 10m, 10m, 0m),
            (100_000m, 12, 20m, 10m, 0m),
            (100_000m, 12, 10m, 101m, 0m),
            (100_000m, 12, 10m, 10m, 101m)
        };

        foreach (var item in invalid)
        {
            Assert.Throws<ValidationException>(() => FinancialCalculator.Calculate(
                item.amount, item.months, item.min, item.max, PaymentType.Annuity, item.commission));
        }
    }
}
