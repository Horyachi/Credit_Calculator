using System.Globalization;

namespace NPK.CreditCalculator.Core;

public sealed class Role
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

public sealed class User
{
    public int Id { get; set; }
    public string Login { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string Salt { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public int RoleId { get; set; }
    public UserRole Role { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public string RoleName => Role.ToRussian();
    public string ActiveDisplay => IsActive ? "Активен" : "Заблокирован";
}

public sealed class Bank
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string LicenseNumber { get; set; } = string.Empty;
    public string Website { get; set; } = string.Empty;
    public string City { get; set; } = "Пермь";
    public bool IsActive { get; set; } = true;
}

public sealed class CreditProgram
{
    public int Id { get; set; }
    public int BankId { get; set; }
    public string BankName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public ProgramType Type { get; set; }
    public decimal RateMin { get; set; }
    public decimal RateMax { get; set; }
    public decimal MinAmount { get; set; }
    public decimal MaxAmount { get; set; }
    public int MinTermMonths { get; set; }
    public int MaxTermMonths { get; set; }
    public decimal CommissionPercent { get; set; }
    public bool InsuranceRequired { get; set; }
    public string WebsiteUrl { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
    public string Notes { get; set; } = string.Empty;

    public string TypeDisplay => Type.ToRussian();
    public string RateDisplay => RateMin == RateMax
        ? string.Format(CultureInfo.InvariantCulture, "{0:0.##}%", RateMin)
        : string.Format(CultureInfo.InvariantCulture, "{0:0.##}–{1:0.##}%", RateMin, RateMax);
    public string AmountDisplay => $"{FormatMoney(MinAmount)} – {FormatMoney(MaxAmount)} ₽";
    public string TermDisplay => $"{MinTermMonths}–{MaxTermMonths} мес.";
    public string StatusDisplay => IsActive ? "Действует" : "Архив";
    public string InsuranceDisplay => InsuranceRequired ? "Да" : "Нет";

    private static string FormatMoney(decimal value) => value.ToString("N0", CultureInfo.InvariantCulture).Replace(',', ' ');
}

public sealed class ScheduleRow
{
    public int Month { get; set; }
    public decimal Payment { get; set; }
    public decimal PrincipalPart { get; set; }
    public decimal InterestPart { get; set; }
    public decimal RemainingDebt { get; set; }
}

public sealed class Calculation
{
    public int Id { get; set; }
    public int? UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public int? ProgramId { get; set; }
    public string BankName { get; set; } = string.Empty;
    public string ProgramName { get; set; } = "Ручной расчёт";
    public string Title { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public int TermMonths { get; set; }
    public PaymentType PaymentType { get; set; }
    public decimal RateMin { get; set; }
    public decimal RateMax { get; set; }
    public decimal MonthlyPaymentMin { get; set; }
    public decimal MonthlyPaymentMax { get; set; }
    public decimal FirstPaymentMin { get; set; }
    public decimal FirstPaymentMax { get; set; }
    public decimal LastPaymentMin { get; set; }
    public decimal LastPaymentMax { get; set; }
    public decimal OverpaymentMin { get; set; }
    public decimal OverpaymentMax { get; set; }
    public decimal CommissionAmount { get; set; }
    public decimal TotalCostMin { get; set; }
    public decimal TotalCostMax { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public string Comment { get; set; } = string.Empty;
    public List<ScheduleRow> Schedule { get; set; } = new();

    public string PaymentTypeDisplay => PaymentType.ToRussian();
    public string RateDisplay => RateMin == RateMax ? $"{RateMin:0.##}%" : $"{RateMin:0.##}–{RateMax:0.##}%";
    public string CreatedAtDisplay => CreatedAt.ToString("dd.MM.yyyy HH:mm");
}

public sealed class AuthResult
{
    public bool Success { get; init; }
    public string Error { get; init; } = string.Empty;
    public User? User { get; init; }

    public static AuthResult Ok(User user) => new() { Success = true, User = user };
    public static AuthResult Fail(string error) => new() { Success = false, Error = error };
}

public sealed class ValidationException : Exception
{
    public ValidationException(string message) : base(message) { }
}
