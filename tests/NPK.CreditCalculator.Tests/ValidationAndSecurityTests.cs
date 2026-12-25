using NPK.CreditCalculator.Core;
using Xunit;

namespace NPK.CreditCalculator.Tests;

public class ValidationTests
{
    [Theory]
    [InlineData("500000", 500000)]
    [InlineData("500 000", 500000)]
    [InlineData("500\u00A0000 ₽", 500000)]
    [InlineData("1 234,50", 1234.5)]
    [InlineData(" 10000 ", 10000)]
    public void TryParseMoney_ValidStrings_ReturnsTrue(string input, decimal expected)
    {
        Assert.True(InputValidator.TryParseMoney(input, out var value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("12,34,56")]
    public void TryParseMoney_InvalidStrings_ReturnsFalse(string input)
        => Assert.False(InputValidator.TryParseMoney(input, out _));

    [Theory]
    [InlineData("36", 36)]
    [InlineData(" 360 ", 360)]
    public void TryParseInt_Valid_ReturnsTrue(string input, int expected)
    {
        Assert.True(InputValidator.TryParseInt(input, out var value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("3.5")]
    [InlineData("abc")]
    public void TryParseInt_Invalid_ReturnsFalse(string input)
        => Assert.False(InputValidator.TryParseInt(input, out _));

    [Theory]
    [InlineData("admin")]
    [InlineData("user_01")]
    [InlineData("a.b-c")]
    [InlineData("Abc123")]
    public void ValidateLogin_Valid_DoesNotThrow(string login)
        => InputValidator.ValidateLogin(login);

    [Theory]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("логин")]
    [InlineData("user with space")]
    [InlineData("user@mail")]
    public void ValidateLogin_Invalid_Throws(string login)
        => Assert.Throws<ValidationException>(() => InputValidator.ValidateLogin(login));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("А")]
    public void ValidateFullName_Invalid_Throws(string? name)
        => Assert.Throws<ValidationException>(() => InputValidator.ValidateFullName(name));

    [Fact]
    public void ValidateFullName_Valid_DoesNotThrow()
        => InputValidator.ValidateFullName("Рогов Дмитрий Дмитриевич");

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345")]
    public void ValidatePassword_Invalid_Throws(string? password)
        => Assert.Throws<ValidationException>(() => InputValidator.ValidatePassword(password));

    [Fact]
    public void ValidatePassword_Valid_DoesNotThrow()
        => InputValidator.ValidatePassword("admin123");

    [Fact]
    public void ValidateProgram_Valid_DoesNotThrow()
        => InputValidator.ValidateProgram(CreateProgram());

    [Fact]
    public void ValidateProgram_EmptyBank_Throws()
    {
        var p = CreateProgram();
        p.BankName = " ";
        Assert.Throws<ValidationException>(() => InputValidator.ValidateProgram(p));
    }

    [Fact]
    public void ValidateProgram_RateMinGreaterThanMax_Throws()
    {
        var p = CreateProgram();
        p.RateMin = 25; p.RateMax = 20;
        Assert.Throws<ValidationException>(() => InputValidator.ValidateProgram(p));
    }

    [Fact]
    public void ValidateProgram_AmountMinGreaterThanMax_Throws()
    {
        var p = CreateProgram();
        p.MinAmount = 1_000_000; p.MaxAmount = 500_000;
        Assert.Throws<ValidationException>(() => InputValidator.ValidateProgram(p));
    }

    [Fact]
    public void ValidateProgram_TermMinGreaterThanMax_Throws()
    {
        var p = CreateProgram();
        p.MinTermMonths = 60; p.MaxTermMonths = 12;
        Assert.Throws<ValidationException>(() => InputValidator.ValidateProgram(p));
    }

    [Theory]
    [InlineData("ftp://example.ru")]
    [InlineData("not-a-url")]
    public void ValidateProgram_InvalidUrl_Throws(string url)
    {
        var p = CreateProgram();
        p.WebsiteUrl = url;
        Assert.Throws<ValidationException>(() => InputValidator.ValidateProgram(p));
    }

    [Fact]
    public void IsProgramCompatible_ChecksActiveAmountAndTerm()
    {
        var p = CreateProgram();
        Assert.True(InputValidator.IsProgramCompatible(p, 500_000m, 36));
        Assert.False(InputValidator.IsProgramCompatible(p, 99_999m, 36));
        Assert.False(InputValidator.IsProgramCompatible(p, 500_000m, 6));
        p.IsActive = false;
        Assert.False(InputValidator.IsProgramCompatible(p, 500_000m, 36));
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
        CommissionPercent = 0m,
        WebsiteUrl = "https://example.ru/credit"
    };
}

public class PasswordHasherTests
{
    [Fact]
    public void HashPassword_ReturnsDifferentSaltAndHash()
    {
        var first = PasswordHasher.HashPassword("secret123");
        var second = PasswordHasher.HashPassword("secret123");

        Assert.NotEqual(first.Salt, second.Salt);
        Assert.NotEqual(first.Hash, second.Hash);
        Assert.DoesNotContain("secret123", first.Hash);
    }

    [Fact]
    public void VerifyPassword_CorrectPassword_ReturnsTrue()
    {
        var (hash, salt) = PasswordHasher.HashPassword("P@ssw0rd!");
        Assert.True(PasswordHasher.VerifyPassword("P@ssw0rd!", hash, salt));
    }

    [Theory]
    [InlineData("wrong")]
    [InlineData("P@ssw0rd")]
    [InlineData("")]
    public void VerifyPassword_WrongPassword_ReturnsFalse(string candidate)
    {
        var (hash, salt) = PasswordHasher.HashPassword("P@ssw0rd!");
        Assert.False(PasswordHasher.VerifyPassword(candidate, hash, salt));
    }

    [Theory]
    [InlineData("not-base64", "not-base64")]
    [InlineData("", "")]
    public void VerifyPassword_MalformedData_ReturnsFalse(string hash, string salt)
        => Assert.False(PasswordHasher.VerifyPassword("secret", hash, salt));

    [Fact]
    public void HashPassword_Empty_Throws()
        => Assert.Throws<ValidationException>(() => PasswordHasher.HashPassword(""));
}

public class AccessControlTests
{
    [Theory]
    [InlineData(UserRole.Admin, true, true, true)]
    [InlineData(UserRole.Manager, true, false, true)]
    [InlineData(UserRole.Client, false, false, false)]
    public void Permissions_MatchRoleMatrix(UserRole role, bool managePrograms, bool manageUsers, bool viewAll)
    {
        Assert.Equal(managePrograms, AccessControl.CanManagePrograms(role));
        Assert.Equal(manageUsers, AccessControl.CanManageUsers(role));
        Assert.Equal(viewAll, AccessControl.CanViewAllCalculations(role));
    }

    [Fact]
    public void OnlyAdmin_CanDeleteOtherCalculations()
    {
        Assert.True(AccessControl.CanDeleteOtherCalculations(UserRole.Admin));
        Assert.False(AccessControl.CanDeleteOtherCalculations(UserRole.Manager));
        Assert.False(AccessControl.CanDeleteOtherCalculations(UserRole.Client));
    }

    [Theory]
    [InlineData("Admin", UserRole.Admin)]
    [InlineData("менеджер", UserRole.Manager)]
    [InlineData("CLIENT", UserRole.Client)]
    public void ParseRole_SupportsEnglishAndRussian(string input, UserRole expected)
        => Assert.Equal(expected, EnumDisplay.ParseRole(input));

    [Theory]
    [InlineData("Потребительский кредит", ProgramType.Consumer)]
    [InlineData("Consumer", ProgramType.Consumer)]
    [InlineData("автокредит", ProgramType.Auto)]
    [InlineData("Ипотека", ProgramType.Mortgage)]
    [InlineData("рефинансирование", ProgramType.Refinance)]
    public void ParseProgramType_SupportsRussianAndEnglish(string input, ProgramType expected)
        => Assert.Equal(expected, EnumDisplay.ParseProgramType(input));

    [Fact]
    public void ParseProgramType_Unknown_Throws()
        => Assert.Throws<ValidationException>(() => EnumDisplay.ParseProgramType("Лизинг"));
}
