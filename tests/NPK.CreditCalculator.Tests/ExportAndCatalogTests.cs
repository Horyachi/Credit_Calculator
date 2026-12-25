using NPK.CreditCalculator.Core;
using Xunit;

namespace NPK.CreditCalculator.Tests;

public class ProgramCatalogTests
{
    private static List<CreditProgram> SamplePrograms() => new()
    {
        new CreditProgram { Id = 1, BankName = "Альфа-Банк", Name = "Кредит наличными", Type = ProgramType.Consumer, RateMin = 18.9m, RateMax = 24.9m, MinAmount = 50_000m, MaxAmount = 3_000_000m, MinTermMonths = 12, MaxTermMonths = 60, IsActive = true },
        new CreditProgram { Id = 2, BankName = "Сбербанк", Name = "Автокредит", Type = ProgramType.Auto, RateMin = 17.5m, RateMax = 22.5m, MinAmount = 300_000m, MaxAmount = 6_000_000m, MinTermMonths = 12, MaxTermMonths = 84, IsActive = true },
        new CreditProgram { Id = 3, BankName = "ВТБ", Name = "Ипотека Семейная", Type = ProgramType.Mortgage, RateMin = 6m, RateMax = 6.5m, MinAmount = 1_000_000m, MaxAmount = 12_000_000m, MinTermMonths = 12, MaxTermMonths = 360, IsActive = true },
        new CreditProgram { Id = 4, BankName = "Старый Банк", Name = "Архивный кредит", Type = ProgramType.Consumer, RateMin = 15m, RateMax = 20m, MinAmount = 50_000m, MaxAmount = 1_000_000m, MinTermMonths = 12, MaxTermMonths = 60, IsActive = false }
    };

    [Fact]
    public void Filter_BySearchMatchesBankAndName()
    {
        var result = ProgramCatalog.Filter(SamplePrograms(), search: "сбер");
        Assert.Single(result);
        Assert.Equal("Автокредит", result[0].Name);
    }

    [Fact]
    public void Filter_ByType_ReturnsOnlySelectedType()
    {
        var result = ProgramCatalog.Filter(SamplePrograms(), type: ProgramType.Mortgage);
        Assert.Single(result);
        Assert.Equal(ProgramType.Mortgage, result[0].Type);
    }

    [Fact]
    public void Filter_OnlyActive_ExcludesArchived()
    {
        var result = ProgramCatalog.Filter(SamplePrograms(), onlyActive: true);
        Assert.Equal(3, result.Count);
        Assert.DoesNotContain(result, p => !p.IsActive);
    }

    [Fact]
    public void Filter_ByAmountAndTerm_ReturnsCompatiblePrograms()
    {
        var result = ProgramCatalog.Filter(SamplePrograms(), onlyActive: true, amount: 500_000m, months: 36);
        Assert.Equal(2, result.Count);
        Assert.DoesNotContain(result, p => p.Type == ProgramType.Mortgage);
    }

    [Fact]
    public void Filter_NoMatches_ReturnsEmptyList()
    {
        var result = ProgramCatalog.Filter(SamplePrograms(), search: "несуществующий банк");
        Assert.Empty(result);
    }

    [Fact]
    public void Compare_OrdersByTotalCostAndAssignsRanks()
    {
        var rows = ProgramCatalog.Compare(SamplePrograms(), 500_000m, 36, PaymentType.Annuity);

        Assert.Equal(2, rows.Count);
        Assert.Equal(1, rows[0].Rank);
        Assert.Equal(2, rows[1].Rank);
        Assert.True(rows[0].Result.TotalCostMin <= rows[1].Result.TotalCostMin);
        Assert.Equal("Сбербанк", rows[0].Program.BankName);
        Assert.Equal("Автокредит", rows[0].Program.Name);
    }

    [Fact]
    public void Compare_EmptyWhenAmountOutOfRange()
    {
        var rows = ProgramCatalog.Compare(SamplePrograms(), 10_000m, 36, PaymentType.Annuity);
        Assert.Empty(rows);
    }

    [Fact]
    public void Compare_CommissionProgramCanLoseByTotalCost()
    {
        var programs = new List<CreditProgram>
        {
            new() { Id = 1, BankName = "А", Name = "Низкая ставка с комиссией", Type = ProgramType.Consumer, RateMin = 15m, RateMax = 15m, MinAmount = 10_000m, MaxAmount = 5_000_000m, MinTermMonths = 6, MaxTermMonths = 60, CommissionPercent = 10m, IsActive = true },
            new() { Id = 2, BankName = "Б", Name = "Ставка выше без комиссии", Type = ProgramType.Consumer, RateMin = 21m, RateMax = 21m, MinAmount = 10_000m, MaxAmount = 5_000_000m, MinTermMonths = 6, MaxTermMonths = 60, CommissionPercent = 0m, IsActive = true }
        };

        var rows = ProgramCatalog.Compare(programs, 500_000m, 24, PaymentType.Annuity);
        Assert.Equal(2, rows.Count);
        Assert.Equal(1, rows[0].Rank);
        Assert.Equal("Б", rows[0].Program.BankName);
        Assert.True(rows[0].Result.TotalCostMin < rows[1].Result.TotalCostMin);
    }

    [Fact]
    public void Compare_DifferentiatedPaymentsUseFirstPaymentForOrderingTieBreak()
    {
        var rows = ProgramCatalog.Compare(SamplePrograms(), 500_000m, 36, PaymentType.Differentiated);
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.True(r.Result.IsDifferentiated));
        Assert.True(rows[0].Result.FirstPaymentMin > rows[0].Result.LastPaymentMin);
    }
}

public class ReportExporterTests
{
    private static Calculation CreateCalculation()
    {
        var result = FinancialCalculator.Calculate(500_000m, 12, 19.9m, 24.9m, PaymentType.Annuity, 1.5m, buildSchedules: true);
        return CalculationFactory.Create(1, "Рогов Дмитрий Дмитриевич", null, "Тестовый расчёт; с разделителем",
            500_000m, 12, PaymentType.Annuity, 19.9m, 24.9m, 1.5m, result, "Комментарий", new DateTime(2026, 12, 20, 14, 30, 0));
    }

    [Fact]
    public void CalculationsToCsv_ContainsHeaderAndRow()
    {
        var csv = ReportExporter.CalculationsToCsv(new[] { CreateCalculation() });
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries);

        Assert.StartsWith("Номер;Дата;", lines[0]);
        Assert.Contains("\"Тестовый расчёт; с разделителем\"", lines[1]);
        Assert.Contains("500000.00", lines[1]);
        Assert.Null(Record.Exception(() => csv.Split('\n')));
    }

    [Fact]
    public void ScheduleToCsv_ContainsAllRows()
    {
        var calc = CreateCalculation();
        var csv = ReportExporter.ScheduleToCsv(calc.Schedule);
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries);

        Assert.StartsWith("Месяц;Платёж;", lines[0]);
        Assert.Equal(13, lines.Length);
    }

    [Fact]
    public void BuildHtmlReport_ContainsSummaryAndSchedule()
    {
        var calc = CreateCalculation();
        calc.Id = 42;
        var html = ReportExporter.BuildHtmlReport(calc);

        Assert.Contains("Отчёт по расчёту кредита № 42", html);
        Assert.Contains("Рогов Дмитрий Дмитриевич", html);
        Assert.Contains("График платежей", html);
        Assert.Contains("<table>", html);
        Assert.Contains("Тестовый расчёт; с разделителем", html);
    }

    [Fact]
    public void BuildHtmlReport_EncodesHtmlInjection()
    {
        var calc = CreateCalculation();
        calc.Title = "<script>alert(1)</script>";
        calc.Comment = "<b>test</b>";
        var html = ReportExporter.BuildHtmlReport(calc);

        Assert.DoesNotContain("<script>alert(1)</script>", html);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html);
        Assert.Contains("&lt;b&gt;test&lt;/b&gt;", html);
    }
}

public class CalculationFactoryTests
{
    [Fact]
    public void Create_MapsResultAndGeneratesTitle()
    {
        var program = new CreditProgram { Id = 7, BankName = "ПАО Сбербанк", Name = "Кредит наличными" };
        var result = FinancialCalculator.Calculate(300_000m, 24, 19.9m, 24.9m, PaymentType.Annuity, 0m, true);
        var calc = CalculationFactory.Create(3, "Кузнецова Мария", program, null, 300_000m, 24,
            PaymentType.Annuity, 19.9m, 24.9m, 0m, result);

        Assert.Equal(3, calc.UserId);
        Assert.Equal(7, calc.ProgramId);
        Assert.Equal("ПАО Сбербанк — Кредит наличными", calc.Title);
        Assert.Equal(result.OverpaymentMin, calc.OverpaymentMin);
        Assert.Equal(24, calc.Schedule.Count);
        Assert.Equal("Аннуитетный", calc.PaymentTypeDisplay);
        Assert.Equal("19,9–24,9%", calc.RateDisplay);
    }

    [Fact]
    public void Create_ManualCalculation_UsesManualTitle()
    {
        var result = FinancialCalculator.Calculate(100_000m, 12, 15m, 15m, PaymentType.Differentiated);
        var calc = CalculationFactory.Create(null, "Система", null, "  ", 100_000m, 12,
            PaymentType.Differentiated, 15m, 15m, 0m, result, "  комментарий  ");

        Assert.Equal("Ручной расчёт", calc.BankName);
        Assert.Null(calc.ProgramId);
        Assert.Contains("Ручной расчёт", calc.Title);
        Assert.Equal("комментарий", calc.Comment);
        Assert.Equal("15%", calc.RateDisplay);
    }
}
