using System.Globalization;
using System.Text.RegularExpressions;

namespace NPK.CreditCalculator.App.ViewModels;

internal static class UiFormat
{
    public static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

    public static string Money(decimal value) => value.ToString("N0", Ru) + " ₽";

    public static string MoneyRange(decimal min, decimal max)
        => min == max ? Money(min) : $"{min.ToString("N0", Ru)} – {max.ToString("N0", Ru)} ₽";

    public static string Percent(decimal value) => value.ToString("0.##", Ru) + "%";

    public static string RateRange(decimal min, decimal max)
        => min == max ? Percent(min) : $"{min.ToString("0.##", Ru)}–{max.ToString("0.##", Ru)}%";

    public static string ShortProgramName(string name, int maxLength = 34)
    {
        if (name.Length <= maxLength) return name;
        return name[..(maxLength - 1)].TrimEnd() + "…";
    }

    public static string ShortBankName(string bank)
    {
        var result = bank.Replace("«", string.Empty).Replace("»", string.Empty);
        result = Regex.Replace(result, @"\b(ПАО|АО|ООО|ЗАО|ОАО)\b", string.Empty);
        result = result.Replace("()", string.Empty).Replace("( )", string.Empty);
        result = Regex.Replace(result, @"^\s*Банк\s+", string.Empty);
        return Regex.Replace(result, @"\s{2,}", " ").Trim();
    }

    public static string ExtractQuoted(string name)
    {
        var start = name.IndexOf('«');
        var end = name.IndexOf('»');
        return start >= 0 && end > start ? name[(start + 1)..end].Trim() : string.Empty;
    }
}
