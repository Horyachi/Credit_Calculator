namespace NPK.CreditCalculator.Core;

/// <summary>Результат расчёта кредита для диапазона ставок.</summary>
public sealed class CalculationResult
{
    public decimal Amount { get; init; }
    public int TermMonths { get; init; }
    public PaymentType PaymentType { get; init; }
    public decimal RateMin { get; init; }
    public decimal RateMax { get; init; }
    public decimal CommissionPercent { get; init; }
    public decimal CommissionAmount { get; init; }
    public decimal MonthlyPaymentMin { get; init; }
    public decimal MonthlyPaymentMax { get; init; }
    public decimal FirstPaymentMin { get; init; }
    public decimal FirstPaymentMax { get; init; }
    public decimal LastPaymentMin { get; init; }
    public decimal LastPaymentMax { get; init; }
    public decimal OverpaymentMin { get; init; }
    public decimal OverpaymentMax { get; init; }
    public decimal TotalPaidMin { get; init; }
    public decimal TotalPaidMax { get; init; }
    public List<ScheduleRow> Schedule { get; init; } = new();
    public List<ScheduleRow> ScheduleAtMaxRate { get; init; } = new();

    public decimal TotalCostMin => OverpaymentMin + CommissionAmount;
    public decimal TotalCostMax => OverpaymentMax + CommissionAmount;
    public bool IsDifferentiated => PaymentType == PaymentType.Differentiated;
}

/// <summary>
/// Финансовый расчёт кредита: аннуитетные и дифференцированные платежи,
/// график погашения, переплата и единовременная комиссия.
/// </summary>
public static class FinancialCalculator
{
    public const decimal MinAmount = 10_000m;
    public const decimal MaxAmount = 50_000_000m;
    public const int MinTermMonths = 1;
    public const int MaxTermMonths = 360;
    public const decimal MinRate = 0m;
    public const decimal MaxRate = 100m;
    public const decimal MinCommission = 0m;
    public const decimal MaxCommission = 100m;

    public static CalculationResult Calculate(
        decimal amount,
        int months,
        decimal annualRateMin,
        decimal annualRateMax,
        PaymentType paymentType,
        decimal commissionPercent = 0m,
        bool buildSchedules = false)
    {
        ValidateParameters(amount, months, annualRateMin, annualRateMax, commissionPercent);

        var commission = Round(amount * commissionPercent / 100m);
        var min = CalculateAtRate(amount, months, annualRateMin, paymentType, buildSchedules);
        var max = annualRateMax == annualRateMin
            ? min
            : CalculateAtRate(amount, months, annualRateMax, paymentType, buildSchedules);

        return new CalculationResult
        {
            Amount = amount,
            TermMonths = months,
            PaymentType = paymentType,
            RateMin = annualRateMin,
            RateMax = annualRateMax,
            CommissionPercent = commissionPercent,
            CommissionAmount = commission,
            MonthlyPaymentMin = min.MonthlyPayment,
            MonthlyPaymentMax = max.MonthlyPayment,
            FirstPaymentMin = min.FirstPayment,
            FirstPaymentMax = max.FirstPayment,
            LastPaymentMin = min.LastPayment,
            LastPaymentMax = max.LastPayment,
            OverpaymentMin = min.Overpayment,
            OverpaymentMax = max.Overpayment,
            TotalPaidMin = min.TotalPaid,
            TotalPaidMax = max.TotalPaid,
            Schedule = min.Schedule,
            ScheduleAtMaxRate = max.Schedule
        };
    }

    public static void ValidateParameters(
        decimal amount,
        int months,
        decimal annualRateMin,
        decimal annualRateMax,
        decimal commissionPercent)
    {
        if (amount < MinAmount || amount > MaxAmount)
            throw new ValidationException(
                $"Сумма кредита должна быть в диапазоне от {MinAmount:N0} до {MaxAmount:N0} ₽.");

        if (months < MinTermMonths || months > MaxTermMonths)
            throw new ValidationException(
                $"Срок кредита должен быть от {MinTermMonths} до {MaxTermMonths} месяцев.");

        if (annualRateMin < MinRate || annualRateMax > MaxRate)
            throw new ValidationException("Процентная ставка должна быть в диапазоне от 0 до 100%.");

        if (annualRateMin > annualRateMax)
            throw new ValidationException("Минимальная ставка не может превышать максимальную.");

        if (commissionPercent < MinCommission || commissionPercent > MaxCommission)
            throw new ValidationException("Комиссия должна быть в диапазоне от 0 до 100%.");
    }

    public static decimal AnnuityPayment(decimal amount, decimal monthlyRate, int months)
    {
        if (amount <= 0 || months <= 0)
            throw new ValidationException("Сумма и срок кредита должны быть положительными.");

        if (monthlyRate <= 0)
            return Round(amount / months);

        var r = (double)monthlyRate;
        var factor = Math.Pow(1d + r, months);
        var payment = (double)amount * r * factor / (factor - 1d);
        return Round((decimal)payment);
    }

    private static RateCalculation CalculateAtRate(
        decimal amount,
        int months,
        decimal annualRate,
        PaymentType paymentType,
        bool buildSchedule)
    {
        var monthlyRate = annualRate / 12m / 100m;

        if (paymentType == PaymentType.Annuity)
        {
            var monthly = AnnuityPayment(amount, monthlyRate, months);
            var total = monthly * months;
            var overpayment = total - amount;
            var schedule = buildSchedule ? BuildAnnuitySchedule(amount, monthlyRate, months, monthly) : new List<ScheduleRow>();

            return new RateCalculation(monthly, monthly, monthly, overpayment, total, schedule);
        }

        var principalPart = amount / months;
        var firstPayment = Round(principalPart + amount * monthlyRate);
        var lastPayment = Round(principalPart + principalPart * monthlyRate);
        var interest = amount * monthlyRate * (months + 1) / 2m;
        var totalPaid = amount + Round(interest);
        var differentiatedSchedule = buildSchedule
            ? BuildDifferentiatedSchedule(amount, monthlyRate, months)
            : new List<ScheduleRow>();

        return new RateCalculation(
            firstPayment,
            lastPayment,
            firstPayment,
            Round(interest),
            totalPaid,
            differentiatedSchedule);
    }

    private static List<ScheduleRow> BuildAnnuitySchedule(decimal amount, decimal monthlyRate, int months, decimal payment)
    {
        var rows = new List<ScheduleRow>(months);
        var debt = amount;

        for (var month = 1; month <= months; month++)
        {
            var interest = Round(debt * monthlyRate);
            decimal principal;
            decimal total;

            if (month == months)
            {
                principal = debt;
                total = principal + interest;
            }
            else
            {
                principal = payment - interest;
                if (principal < 0) principal = 0;
                total = payment;
            }

            debt = Round(debt - principal);
            if (month == months) debt = 0;

            rows.Add(new ScheduleRow
            {
                Month = month,
                Payment = total,
                PrincipalPart = principal,
                InterestPart = interest,
                RemainingDebt = debt
            });
        }

        return rows;
    }

    private static List<ScheduleRow> BuildDifferentiatedSchedule(decimal amount, decimal monthlyRate, int months)
    {
        var rows = new List<ScheduleRow>(months);
        var debt = amount;
        var basePrincipal = amount / months;

        for (var month = 1; month <= months; month++)
        {
            var interest = Round(debt * monthlyRate);
            var principal = month == months ? debt : basePrincipal;
            var payment = Round(principal + interest);
            debt = month == months ? 0 : Round(debt - principal);

            rows.Add(new ScheduleRow
            {
                Month = month,
                Payment = payment,
                PrincipalPart = principal,
                InterestPart = interest,
                RemainingDebt = debt
            });
        }

        return rows;
    }

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private sealed record RateCalculation(
        decimal FirstPayment,
        decimal LastPayment,
        decimal MonthlyPayment,
        decimal Overpayment,
        decimal TotalPaid,
        List<ScheduleRow> Schedule);
}
