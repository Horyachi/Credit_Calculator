using CreditCalculator.Core;
using Xunit;

namespace CreditCalculator.Tests;

public class CatalogExportTests
{
    [Fact]
    public void ProgramCatalog_FilterAppliesSearchTypeActiveAndCompatibility()
    {
        var programs = SamplePrograms();

        Assert.Single(ProgramCatalog.Filter(programs, search: "сбер"));
        Assert.Single(ProgramCatalog.Filter(programs, type: ProgramType.Mortgage));
        Assert.Equal(3, ProgramCatalog.Filter(programs, onlyActive: true).Count);

        var compatible = ProgramCatalog.Filter(programs, onlyActive: true, amount: 500_000m, months: 36);
        Assert.Equal(2, compatible.Count);
        Assert.DoesNotContain(compatible, p => p.Type == ProgramType.Mortgage);
        Assert.Empty(ProgramCatalog.Filter(programs, search: "несуществующий банк"));
    }

    [Fact]
    public void ProgramCatalog_CompareOrdersByTotalCostAndAccountsCommission()
    {
        var programs = new List<CreditProgram>
        {
            new() { Id = 1, BankName = "А", Name = "Низкая ставка с комиссией", Type = ProgramType.Consumer, RateMin = 15m, RateMax = 15m, MinAmount = 10_000m, MaxAmount = 5_000_000m, MinTermMonths = 6, MaxTermMonths = 60, CommissionPercent = 10m, IsActive = true },
            new() { Id = 2, BankName = "Б", Name = "Ставка выше без комиссии", Type = ProgramType.Consumer, RateMin = 21m, RateMax = 21m, MinAmount = 10_000m, MaxAmount = 5_000_000m, MinTermMonths = 6, MaxTermMonths = 60, CommissionPercent = 0m, IsActive = true }
        };

        var rows = ProgramCatalog.Compare(programs, 500_000m, 24, PaymentType.Annuity);

        Assert.Equal(2, rows.Count);
        Assert.Equal(1, rows[0].Rank);
        Assert.Equal(2, rows[1].Rank);
        Assert.Equal("Б", rows[0].Program.BankName);
        Assert.True(rows[0].Result.TotalCostMin < rows[1].Result.TotalCostMin);
    }

    [Fact]
    public void ProgramCatalog_CompareReturnsEmptyWhenNothingMatches()
    {
        Assert.Empty(ProgramCatalog.Compare(SamplePrograms(), 10_000m, 36, PaymentType.Annuity));
    }

    [Fact]
    public void ReportExporter_BuildsCsvAndSafeHtmlReport()
    {
        var result = FinancialCalculator.Calculate(500_000m, 12, 19.9m, 24.9m, PaymentType.Annuity, 1.5m, buildSchedules: true);
        var calculation = CalculationFactory.Create(1, "Рогов Дмитрий Дмитриевич", null, "Тестовый расчёт; с разделителем",
            500_000m, 12, PaymentType.Annuity, 19.9m, 24.9m, 1.5m, result);
        calculation.Id = 42;
        calculation.Comment = "<b>test</b>";

        var csv = ReportExporter.CalculationsToCsv(new[] { calculation });
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.StartsWith("Номер;Дата;", lines[0]);
        Assert.Contains("\"Тестовый расчёт; с разделителем\"", lines[1]);

        var scheduleCsv = ReportExporter.ScheduleToCsv(calculation.Schedule);
        Assert.Equal(13, scheduleCsv.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);

        var html = ReportExporter.BuildHtmlReport(calculation);
        Assert.Contains("Отчёт по расчёту кредита № 42", html);
        Assert.Contains("График платежей", html);
        Assert.Contains("&lt;b&gt;test&lt;/b&gt;", html);
        Assert.DoesNotContain("<b>test</b>", html);
    }

    [Fact]
    public void CalculationFactory_MapsResultAndGeneratesTitle()
    {
        var program = new CreditProgram { Id = 7, BankName = "ПАО Сбербанк", Name = "Кредит наличными" };
        var result = FinancialCalculator.Calculate(300_000m, 24, 19.9m, 24.9m, PaymentType.Annuity, 0m, buildSchedules: true);

        var calculation = CalculationFactory.Create(3, "Кузнецова Мария", program, null, 300_000m, 24,
            PaymentType.Annuity, 19.9m, 24.9m, 0m, result);

        Assert.Equal(7, calculation.ProgramId);
        Assert.Equal("ПАО Сбербанк — Кредит наличными", calculation.Title);
        Assert.Equal(result.OverpaymentMin, calculation.OverpaymentMin);
        Assert.Equal(24, calculation.Schedule.Count);
        Assert.Equal("19,9–24,9%", calculation.RateDisplay);

        var manual = CalculationFactory.Create(null, "Система", null, "  ", 100_000m, 12,
            PaymentType.Differentiated, 15m, 15m, 0m, result);
        Assert.Equal("Ручной расчёт", manual.BankName);
        Assert.Null(manual.ProgramId);
        Assert.Contains("Ручной расчёт", manual.Title);
    }

    private static List<CreditProgram> SamplePrograms() => new()
    {
        new CreditProgram { Id = 1, BankName = "Альфа-Банк", Name = "Кредит наличными", Type = ProgramType.Consumer, RateMin = 18.9m, RateMax = 24.9m, MinAmount = 50_000m, MaxAmount = 3_000_000m, MinTermMonths = 12, MaxTermMonths = 60, IsActive = true },
        new CreditProgram { Id = 2, BankName = "Сбербанк", Name = "Автокредит", Type = ProgramType.Auto, RateMin = 17.5m, RateMax = 22.5m, MinAmount = 300_000m, MaxAmount = 6_000_000m, MinTermMonths = 12, MaxTermMonths = 84, IsActive = true },
        new CreditProgram { Id = 3, BankName = "ВТБ", Name = "Ипотека Семейная", Type = ProgramType.Mortgage, RateMin = 6m, RateMax = 6.5m, MinAmount = 1_000_000m, MaxAmount = 12_000_000m, MinTermMonths = 12, MaxTermMonths = 360, IsActive = true },
        new CreditProgram { Id = 4, BankName = "Старый Банк", Name = "Архивный кредит", Type = ProgramType.Consumer, RateMin = 15m, RateMax = 20m, MinAmount = 50_000m, MaxAmount = 1_000_000m, MinTermMonths = 12, MaxTermMonths = 60, IsActive = false }
    };
}
