using System.Text.RegularExpressions;

namespace NPK.CreditCalculator.Core;

/// <summary>Проверка входных данных предметной области.</summary>
public static partial class InputValidator
{
    [GeneratedRegex(@"^[A-Za-z0-9._-]{3,32}$")]
    private static partial Regex LoginRegex();

    public static bool TryParseMoney(string? text, out decimal value)
    {
        value = 0m;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var normalized = text.Trim()
            .Replace("\u00A0", string.Empty)
            .Replace(" ", string.Empty)
            .Replace("₽", string.Empty)
            .Replace(',', '.');

        return decimal.TryParse(
            normalized,
            System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture,
            out value);
    }

    public static bool TryParseInt(string? text, out int value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var normalized = text.Trim().Replace("\u00A0", string.Empty).Replace(" ", string.Empty);
        return int.TryParse(normalized, out value);
    }

    public static void ValidateCalculationInputs(
        decimal amount,
        int months,
        decimal rateMin,
        decimal rateMax,
        decimal commissionPercent)
        => FinancialCalculator.ValidateParameters(amount, months, rateMin, rateMax, commissionPercent);

    public static void ValidateLogin(string? login)
    {
        if (string.IsNullOrWhiteSpace(login) || !LoginRegex().IsMatch(login.Trim()))
            throw new ValidationException(
                "Логин должен содержать от 3 до 32 символов: латинские буквы, цифры, точку, дефис или подчёркивание.");
    }

    public static void ValidateFullName(string? fullName)
    {
        var value = (fullName ?? string.Empty).Trim();
        if (value.Length < 2 || value.Length > 100)
            throw new ValidationException("ФИО пользователя должно содержать от 2 до 100 символов.");
    }

    public static void ValidatePassword(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 6)
            throw new ValidationException("Пароль должен содержать не менее 6 символов.");
        if (password.Length > 64)
            throw new ValidationException("Пароль не должен превышать 64 символа.");
    }

    public static void ValidateProgram(CreditProgram program)
    {
        if (program is null) throw new ValidationException("Кредитная программа не указана.");
        if (string.IsNullOrWhiteSpace(program.BankName))
            throw new ValidationException("Укажите банк.");
        if (program.BankName.Trim().Length > 100)
            throw new ValidationException("Название банка не должно превышать 100 символов.");
        if (string.IsNullOrWhiteSpace(program.Name))
            throw new ValidationException("Укажите название кредитной программы.");
        if (program.Name.Trim().Length > 150)
            throw new ValidationException("Название программы не должно превышать 150 символов.");

        if (program.RateMin < 0 || program.RateMax > 100)
            throw new ValidationException("Ставка должна быть в диапазоне от 0 до 100%.");
        if (program.RateMin > program.RateMax)
            throw new ValidationException("Минимальная ставка не может превышать максимальную.");

        if (program.MinAmount < FinancialCalculator.MinAmount || program.MaxAmount > FinancialCalculator.MaxAmount)
            throw new ValidationException(
                $"Сумма кредита должна быть в диапазоне от {FinancialCalculator.MinAmount:N0} до {FinancialCalculator.MaxAmount:N0} ₽.");
        if (program.MinAmount > program.MaxAmount)
            throw new ValidationException("Минимальная сумма не может превышать максимальную.");

        if (program.MinTermMonths < FinancialCalculator.MinTermMonths || program.MaxTermMonths > FinancialCalculator.MaxTermMonths)
            throw new ValidationException("Срок кредита должен быть от 1 до 360 месяцев.");
        if (program.MinTermMonths > program.MaxTermMonths)
            throw new ValidationException("Минимальный срок не может превышать максимальный.");

        if (program.CommissionPercent < 0 || program.CommissionPercent > 100)
            throw new ValidationException("Комиссия должна быть в диапазоне от 0 до 100%.");

        if (!string.IsNullOrWhiteSpace(program.WebsiteUrl) &&
            (!Uri.TryCreate(program.WebsiteUrl.Trim(), UriKind.Absolute, out var uri) ||
             (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)))
            throw new ValidationException("Ссылка на сайт банка должна начинаться с http:// или https://.");
    }

    public static bool IsProgramCompatible(CreditProgram program, decimal amount, int months)
        => program.IsActive
           && amount >= program.MinAmount
           && amount <= program.MaxAmount
           && months >= program.MinTermMonths
           && months <= program.MaxTermMonths;
}
