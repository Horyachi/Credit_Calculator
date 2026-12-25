using System.Security.Cryptography;

namespace NPK.CreditCalculator.Core;

/// <summary>Хеширование и проверка паролей: PBKDF2-HMAC-SHA256 со случайной солью.</summary>
public static class PasswordHasher
{
    private const int SaltSize = 16;
    private const int KeySize = 32;
    private const int Iterations = 60_000;

    public static (string Hash, string Salt) HashPassword(string password)
    {
        if (string.IsNullOrEmpty(password))
            throw new ValidationException("Пароль не может быть пустым.");

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            KeySize);

        return (Convert.ToBase64String(hash), Convert.ToBase64String(salt));
    }

    public static bool VerifyPassword(string? password, string? hash, string? salt)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(hash) || string.IsNullOrWhiteSpace(salt))
            return false;

        try
        {
            var saltBytes = Convert.FromBase64String(salt);
            var expected = Convert.FromBase64String(hash);
            var actual = Rfc2898DeriveBytes.Pbkdf2(
                password,
                saltBytes,
                Iterations,
                HashAlgorithmName.SHA256,
                expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}

/// <summary>Разграничение прав доступа по ролям.</summary>
public static class AccessControl
{
    public static bool CanManagePrograms(UserRole role) => role is UserRole.Admin or UserRole.Manager;
    public static bool CanManageUsers(UserRole role) => role == UserRole.Admin;
    public static bool CanViewAllCalculations(UserRole role) => role is UserRole.Admin or UserRole.Manager;
    public static bool CanDeleteOtherCalculations(UserRole role) => role == UserRole.Admin;
    public static bool CanExport(UserRole role) => true;
}
