namespace NPK.CreditCalculator.Core;

/// <summary>Роль пользователя информационной системы.</summary>
public enum UserRole
{
    Admin = 1,
    Manager = 2,
    Client = 3
}

/// <summary>Способ погашения кредита.</summary>
public enum PaymentType
{
    Annuity = 0,
    Differentiated = 1
}

/// <summary>Вид кредитного продукта.</summary>
public enum ProgramType
{
    Consumer = 1,
    Auto = 2,
    Mortgage = 3,
    Refinance = 4
}

public static class EnumDisplay
{
    public static string ToRussian(this UserRole role) => role switch
    {
        UserRole.Admin => "Администратор",
        UserRole.Manager => "Менеджер",
        UserRole.Client => "Клиент",
        _ => role.ToString()
    };

    public static string ToRussian(this PaymentType type) => type switch
    {
        PaymentType.Annuity => "Аннуитетный",
        PaymentType.Differentiated => "Дифференцированный",
        _ => type.ToString()
    };

    public static string ToRussian(this ProgramType type) => type switch
    {
        ProgramType.Consumer => "Потребительский кредит",
        ProgramType.Auto => "Автокредит",
        ProgramType.Mortgage => "Ипотека",
        ProgramType.Refinance => "Рефинансирование",
        _ => type.ToString()
    };

    public static UserRole ParseRole(string? value)
    {
        if (Enum.TryParse<UserRole>(value, true, out var role))
            return role;
        return (value ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "администратор" => UserRole.Admin,
            "менеджер" => UserRole.Manager,
            "клиент" => UserRole.Client,
            _ => throw new ValidationException("Неизвестная роль пользователя.")
        };
    }

    public static ProgramType ParseProgramType(string? value)
    {
        if (Enum.TryParse<ProgramType>(value, true, out var type))
            return type;

        var normalized = (value ?? string.Empty).Trim().ToLowerInvariant();
        if (normalized.Contains("потребит") || normalized.Contains("наличн"))
            return ProgramType.Consumer;
        if (normalized.Contains("авто"))
            return ProgramType.Auto;
        if (normalized.Contains("ипотек"))
            return ProgramType.Mortgage;
        if (normalized.Contains("рефинанс"))
            return ProgramType.Refinance;

        throw new ValidationException($"Неизвестный вид кредита: «{value}».");
    }

    public static PaymentType ParsePaymentType(string? value)
    {
        if (Enum.TryParse<PaymentType>(value, true, out var type))
            return type;
        return (value ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "аннуитет" or "аннуитетный" => PaymentType.Annuity,
            "дифференцированный" => PaymentType.Differentiated,
            _ => throw new ValidationException("Неизвестный способ погашения кредита.")
        };
    }
}
