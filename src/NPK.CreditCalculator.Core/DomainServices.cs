using System.Globalization;
using System.Net;
using System.Text;

namespace NPK.CreditCalculator.Core;

/// <summary>Формирование сохранённого расчёта по результату вычисления.</summary>
public static class CalculationFactory
{
    public static Calculation Create(
        int? userId,
        string userName,
        CreditProgram? program,
        string? title,
        decimal amount,
        int months,
        PaymentType paymentType,
        decimal rateMin,
        decimal rateMax,
        decimal commissionPercent,
        CalculationResult result,
        string? comment = null,
        DateTime? createdAt = null)
    {
        if (result is null) throw new ArgumentNullException(nameof(result));

        var autoTitle = program is null
            ? $"Ручной расчёт: {amount:N0} ₽ на {months} мес.".Replace('\u00A0', ' ')
            : $"{program.BankName} — {program.Name}";

        return new Calculation
        {
            UserId = userId,
            UserName = userName ?? string.Empty,
            ProgramId = program?.Id,
            BankName = program?.BankName ?? "Ручной расчёт",
            ProgramName = program?.Name ?? "Ручной расчёт",
            Title = string.IsNullOrWhiteSpace(title) ? autoTitle : title!.Trim(),
            Amount = amount,
            TermMonths = months,
            PaymentType = paymentType,
            RateMin = rateMin,
            RateMax = rateMax,
            MonthlyPaymentMin = result.MonthlyPaymentMin,
            MonthlyPaymentMax = result.MonthlyPaymentMax,
            FirstPaymentMin = result.FirstPaymentMin,
            FirstPaymentMax = result.FirstPaymentMax,
            LastPaymentMin = result.LastPaymentMin,
            LastPaymentMax = result.LastPaymentMax,
            OverpaymentMin = result.OverpaymentMin,
            OverpaymentMax = result.OverpaymentMax,
            CommissionAmount = result.CommissionAmount,
            TotalCostMin = result.TotalCostMin,
            TotalCostMax = result.TotalCostMax,
            CreatedAt = createdAt ?? DateTime.Now,
            Comment = (comment ?? string.Empty).Trim(),
            Schedule = result.Schedule.Select(r => new ScheduleRow
            {
                Month = r.Month,
                Payment = r.Payment,
                PrincipalPart = r.PrincipalPart,
                InterestPart = r.InterestPart,
                RemainingDebt = r.RemainingDebt
            }).ToList()
        };
    }
}

/// <summary>Поиск, фильтрация и сортировка кредитных предложений.</summary>
public static class ProgramCatalog
{
    public static List<CreditProgram> Filter(
        IEnumerable<CreditProgram> source,
        string? search = null,
        ProgramType? type = null,
        bool onlyActive = false,
        decimal? amount = null,
        int? months = null)
    {
        var query = source.AsEnumerable();

        if (onlyActive)
            query = query.Where(p => p.IsActive);

        if (type.HasValue)
            query = query.Where(p => p.Type == type.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(p =>
                p.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                p.BankName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                p.Notes.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        if (amount.HasValue)
            query = query.Where(p => amount.Value >= p.MinAmount && amount.Value <= p.MaxAmount);

        if (months.HasValue)
            query = query.Where(p => months.Value >= p.MinTermMonths && months.Value <= p.MaxTermMonths);

        return query
            .OrderBy(p => p.BankName, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(p => p.RateMin)
            .ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public static List<ComparedProgram> Compare(
        IEnumerable<CreditProgram> programs,
        decimal amount,
        int months,
        PaymentType paymentType)
    {
        var rows = new List<ComparedProgram>();

        foreach (var program in programs)
        {
            if (!InputValidator.IsProgramCompatible(program, amount, months))
                continue;

            try
            {
                var result = FinancialCalculator.Calculate(
                    amount,
                    months,
                    program.RateMin,
                    program.RateMax,
                    paymentType,
                    program.CommissionPercent);

                rows.Add(new ComparedProgram(program, result));
            }
            catch (ValidationException)
            {
                // Некорректные данные программы не должны нарушать работу подбора.
            }
        }

        rows = rows
            .OrderBy(r => r.Result.TotalCostMin)
            .ThenBy(r => r.Result.FirstPaymentMin)
            .ThenBy(r => r.Program.RateMin)
            .ToList();

        for (var i = 0; i < rows.Count; i++)
            rows[i].Rank = i + 1;

        return rows;
    }
}

public sealed class ComparedProgram
{
    public ComparedProgram(CreditProgram program, CalculationResult result)
    {
        Program = program;
        Result = result;
    }

    public CreditProgram Program { get; }
    public CalculationResult Result { get; }
    public int Rank { get; set; }
}

/// <summary>Экспорт расчётов и графиков в CSV и печатную HTML-форму.</summary>
public static class ReportExporter
{
    public static string CalculationsToCsv(IEnumerable<Calculation> calculations)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Номер;Дата;Пользователь;Название;Банк;Программа;Сумма;Срок, мес.;Тип платежа;Ставка, %;Первый платёж;Последний платёж;Переплата (мин.);Переплата (макс.);Комиссия;Полная стоимость (мин.)");
        foreach (var c in calculations)
        {
            sb.AppendLine(string.Join(";",
                c.Id.ToString(CultureInfo.InvariantCulture),
                Escape(c.CreatedAt.ToString("dd.MM.yyyy HH:mm")),
                Escape(c.UserName),
                Escape(c.Title),
                Escape(c.BankName),
                Escape(c.ProgramName),
                Num(c.Amount),
                c.TermMonths.ToString(CultureInfo.InvariantCulture),
                Escape(c.PaymentTypeDisplay),
                Num(c.RateMin) + (c.RateMax == c.RateMin ? string.Empty : "–" + Num(c.RateMax)),
                Num(c.FirstPaymentMin),
                Num(c.LastPaymentMin),
                Num(c.OverpaymentMin),
                Num(c.OverpaymentMax),
                Num(c.CommissionAmount),
                Num(c.TotalCostMin)));
        }
        return sb.ToString();
    }

    public static string ScheduleToCsv(IEnumerable<ScheduleRow> schedule)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Месяц;Платёж;Основной долг;Проценты;Остаток долга");
        foreach (var row in schedule)
        {
            sb.AppendLine(string.Join(";",
                row.Month.ToString(CultureInfo.InvariantCulture),
                Num(row.Payment),
                Num(row.PrincipalPart),
                Num(row.InterestPart),
                Num(row.RemainingDebt)));
        }
        return sb.ToString();
    }

    public static string BuildHtmlReport(Calculation c)
    {
        var culture = CultureInfo.GetCultureInfo("ru-RU");
        string Money(decimal value) => value.ToString("N2", culture) + " ₽";

        var sb = new StringBuilder();
        sb.Append("""
<!DOCTYPE html>
<html lang="ru">
<head>
<meta charset="utf-8">
<title>Отчёт по расчёту кредита</title>
<style>
  body { font-family: "Segoe UI", Arial, sans-serif; color: #172B4D; margin: 32px; }
  h1 { font-size: 22px; margin: 0 0 4px; } h2 { font-size: 16px; margin-top: 28px; }
  .muted { color: #667085; font-size: 12px; }
  .cards { display: flex; flex-wrap: wrap; gap: 12px; margin-top: 18px; }
  .card { border: 1px solid #E4E7EC; border-radius: 10px; padding: 12px 16px; min-width: 180px; }
  .card b { display: block; font-size: 18px; margin-top: 4px; }
  table { border-collapse: collapse; width: 100%; margin-top: 10px; font-size: 12px; }
  th, td { border: 1px solid #D0D5DD; padding: 6px 8px; text-align: right; }
  th { background: #F2F4F7; } td:first-child, th:first-child { text-align: center; }
  .right { text-align: right; }
  @media print { body { margin: 12mm; } }
</style>
</head>
<body>
""");
        sb.Append($"<h1>Отчёт по расчёту кредита № {c.Id}</h1>");
        sb.Append($"<div class=\"muted\">Сформирован: {DateTime.Now:dd.MM.yyyy HH:mm} · NPK Credit Calculator</div>");
        sb.Append($"<h2>{WebUtility.HtmlEncode(c.Title)}</h2>");
        sb.Append($"<div>{WebUtility.HtmlEncode(c.BankName)} · {WebUtility.HtmlEncode(c.ProgramName)}</div>");
        sb.Append("<div class=\"cards\">");
        sb.Append(Card("Сумма кредита", Money(c.Amount)));
        sb.Append(Card("Срок", c.TermMonths + " мес."));
        sb.Append(Card("Ставка", c.RateDisplay));
        sb.Append(Card("Тип платежа", c.PaymentTypeDisplay));
        sb.Append(Card("Первый платёж", Money(c.FirstPaymentMin)));
        sb.Append(Card("Переплата", Money(c.OverpaymentMin) + (c.OverpaymentMax != c.OverpaymentMin ? " – " + Money(c.OverpaymentMax) : string.Empty)));
        sb.Append(Card("Комиссия", Money(c.CommissionAmount)));
        sb.Append(Card("Полная стоимость", Money(c.TotalCostMin) + (c.TotalCostMax != c.TotalCostMin ? " – " + Money(c.TotalCostMax) : string.Empty)));
        sb.Append("</div>");

        if (!string.IsNullOrWhiteSpace(c.Comment))
            sb.Append($"<p><b>Комментарий:</b> {WebUtility.HtmlEncode(c.Comment)}</p>");

        sb.Append("<h2>График платежей (по минимальной ставке)</h2>");
        sb.Append("<table><thead><tr><th>Месяц</th><th>Платёж</th><th>Основной долг</th><th>Проценты</th><th>Остаток долга</th></tr></thead><tbody>");
        foreach (var row in c.Schedule)
        {
            sb.Append($"<tr><td>{row.Month}</td><td>{Money(row.Payment)}</td><td>{Money(row.PrincipalPart)}</td><td>{Money(row.InterestPart)}</td><td>{Money(row.RemainingDebt)}</td></tr>");
        }
        sb.Append("</tbody></table>");
        sb.Append($"<p class=\"muted\">Пользователь: {WebUtility.HtmlEncode(c.UserName)}. Расчёт носит справочный характер и не является офертой.</p>");
        sb.Append("</body></html>");
        return sb.ToString();
    }

    private static string Card(string title, string value) => $"<div class=\"card\">{WebUtility.HtmlEncode(title)}<b>{WebUtility.HtmlEncode(value)}</b></div>";

    private static string Num(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    private static string Escape(string? value)
    {
        value ??= string.Empty;
        if (value.Contains(';') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        return value;
    }
}
