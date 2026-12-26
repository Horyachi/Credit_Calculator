using CreditCalculator.Core;
using Xunit;

namespace CreditCalculator.Tests;

public class ValidationSecurityTests
{
    [Fact]
    public void TryParseMoney_HandlesValidStringsAndRejectsGarbage()
    {
        Assert.True(InputValidator.TryParseMoney("500 000", out var amount));
        Assert.Equal(500_000m, amount);
        Assert.True(InputValidator.TryParseMoney("1 234,50 ₽", out var decimalValue));
        Assert.Equal(1234.5m, decimalValue);
        Assert.False(InputValidator.TryParseMoney("abc", out _));
        Assert.False(InputValidator.TryParseMoney("", out _));
        Assert.False(InputValidator.TryParseInt("3.5", out _));
        Assert.True(InputValidator.TryParseInt(" 36 ", out var months));
        Assert.Equal(36, months);
    }

    [Fact]
    public void ValidateLogin_AcceptsLatinLoginsAndRejectsInvalid()
    {
        InputValidator.ValidateLogin("admin");
        InputValidator.ValidateLogin("user_01");
        Assert.Throws<ValidationException>(() => InputValidator.ValidateLogin(""));
        Assert.Throws<ValidationException>(() => InputValidator.ValidateLogin("ab"));
        Assert.Throws<ValidationException>(() => InputValidator.ValidateLogin("логин"));
    }

    [Fact]
    public void ValidateProgram_RejectsEmptyBankAndInvalidRateRange()
    {
        var valid = CreateProgram();
        InputValidator.ValidateProgram(valid);

        var emptyBank = CreateProgram();
        emptyBank.BankName = " ";
        Assert.Throws<ValidationException>(() => InputValidator.ValidateProgram(emptyBank));

        var badRates = CreateProgram();
        badRates.RateMin = 25m;
        badRates.RateMax = 20m;
        Assert.Throws<ValidationException>(() => InputValidator.ValidateProgram(badRates));
    }

    [Fact]
    public void IsProgramCompatible_ChecksActiveAmountAndTerm()
    {
        var program = CreateProgram();
        Assert.True(InputValidator.IsProgramCompatible(program, 500_000m, 36));
        Assert.False(InputValidator.IsProgramCompatible(program, 99_999m, 36));
        Assert.False(InputValidator.IsProgramCompatible(program, 500_000m, 6));
        program.IsActive = false;
        Assert.False(InputValidator.IsProgramCompatible(program, 500_000m, 36));
    }

    [Fact]
    public void PasswordHasher_HashesWithSaltAndVerifiesPassword()
    {
        var first = PasswordHasher.HashPassword("secret123");
        var second = PasswordHasher.HashPassword("secret123");

        Assert.NotEqual(first.Salt, second.Salt);
        Assert.NotEqual(first.Hash, second.Hash);
        Assert.DoesNotContain("secret123", first.Hash);
        Assert.True(PasswordHasher.VerifyPassword("secret123", first.Hash, first.Salt));
    }

    [Fact]
    public void PasswordHasher_RejectsWrongPasswordAndMalformedHash()
    {
        var (hash, salt) = PasswordHasher.HashPassword("P@ssw0rd!");
        Assert.False(PasswordHasher.VerifyPassword("P@ssw0rd", hash, salt));
        Assert.False(PasswordHasher.VerifyPassword("", hash, salt));
        Assert.False(PasswordHasher.VerifyPassword("secret", "not-base64", "not-base64"));
        Assert.Throws<ValidationException>(() => PasswordHasher.HashPassword(""));
    }

    [Fact]
    public void AccessControl_MatchesRolePermissionMatrix()
    {
        Assert.True(AccessControl.CanManagePrograms(UserRole.Admin));
        Assert.True(AccessControl.CanManagePrograms(UserRole.Manager));
        Assert.False(AccessControl.CanManagePrograms(UserRole.Client));
        Assert.True(AccessControl.CanManageUsers(UserRole.Admin));
        Assert.False(AccessControl.CanManageUsers(UserRole.Manager));
        Assert.False(AccessControl.CanManageUsers(UserRole.Client));
        Assert.True(AccessControl.CanDeleteOtherCalculations(UserRole.Admin));
        Assert.False(AccessControl.CanDeleteOtherCalculations(UserRole.Manager));
    }

    private static CreditProgram CreateProgram() => new()
    {
        BankName = "Тест-Банк",
        Name = "Тестовая программа",
        Type = ProgramType.Consumer,
        RateMin = 15m,
        RateMax = 20m,
        MinAmount = 100_000m,
        MaxAmount = 1_000_000m,
        MinTermMonths = 12,
        MaxTermMonths = 60,
        WebsiteUrl = "https://example.ru/credit"
    };
}
