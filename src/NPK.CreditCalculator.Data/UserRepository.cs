using Microsoft.Data.Sqlite;
using NPK.CreditCalculator.Core;

namespace NPK.CreditCalculator.Data;

public sealed class UserRepository
{
    private readonly DatabaseContext _db;

    public UserRepository(DatabaseContext db) => _db = db;

    public AuthResult Authenticate(string? login, string? password)
    {
        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrEmpty(password))
            return AuthResult.Fail("Введите логин и пароль.");

        using var connection = _db.CreateConnection();
        var user = GetByLogin(connection, login.Trim());
        if (user is null)
            return AuthResult.Fail("Неверный логин или пароль.");

        if (!PasswordHasher.VerifyPassword(password, user.PasswordHash, user.Salt))
            return AuthResult.Fail("Неверный логин или пароль.");

        if (!user.IsActive)
            return AuthResult.Fail("Учётная запись заблокирована. Обратитесь к администратору.");

        return AuthResult.Ok(user);
    }

    public List<User> GetAll()
    {
        using var connection = _db.CreateConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT u.Id, u.Login, u.PasswordHash, u.Salt, u.FullName, u.RoleId, u.IsActive, u.CreatedAt, r.Code AS RoleCode
            FROM Users u
            JOIN Roles r ON r.Id = u.RoleId
            ORDER BY u.FullName COLLATE NOCASE;
            """;
        using var reader = cmd.ExecuteReader();
        var result = new List<User>();
        while (reader.Read())
            result.Add(Map(reader));
        return result;
    }

    public User? GetById(int id)
    {
        using var connection = _db.CreateConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT u.Id, u.Login, u.PasswordHash, u.Salt, u.FullName, u.RoleId, u.IsActive, u.CreatedAt, r.Code AS RoleCode
            FROM Users u
            JOIN Roles r ON r.Id = u.RoleId
            WHERE u.Id = $id;
            """;
        cmd.Parameters.AddWithValue("$id", id);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? Map(reader) : null;
    }

    public User Add(User user, string password)
    {
        InputValidator.ValidateLogin(user.Login);
        InputValidator.ValidateFullName(user.FullName);
        InputValidator.ValidatePassword(password);

        using var connection = _db.CreateConnection();
        if (GetByLogin(connection, user.Login.Trim()) is not null)
            throw new ValidationException($"Пользователь с логином «{user.Login.Trim()}» уже существует.");

        var roleId = GetRoleId(connection, user.Role);
        var (hash, salt) = PasswordHasher.HashPassword(password);
        user.Login = user.Login.Trim();
        user.FullName = user.FullName.Trim();
        user.PasswordHash = hash;
        user.Salt = salt;
        user.RoleId = roleId;
        user.CreatedAt = DateTime.Now;

        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Users (Login, PasswordHash, Salt, FullName, RoleId, IsActive, CreatedAt)
            VALUES ($login, $hash, $salt, $fullName, $roleId, $isActive, $createdAt);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$login", user.Login);
        cmd.Parameters.AddWithValue("$hash", hash);
        cmd.Parameters.AddWithValue("$salt", salt);
        cmd.Parameters.AddWithValue("$fullName", user.FullName);
        cmd.Parameters.AddWithValue("$roleId", roleId);
        cmd.Parameters.AddWithValue("$isActive", user.IsActive ? 1 : 0);
        cmd.Parameters.AddWithValue("$createdAt", DbValue.ToDb(user.CreatedAt));
        user.Id = Convert.ToInt32(cmd.ExecuteScalar());
        return user;
    }

    public void Update(User user)
    {
        InputValidator.ValidateLogin(user.Login);
        InputValidator.ValidateFullName(user.FullName);

        using var connection = _db.CreateConnection();
        using var tx = connection.BeginTransaction();

        var existing = GetById(connection, tx, user.Id)
            ?? throw new ValidationException("Пользователь не найден.");

        var duplicate = GetByLogin(connection, tx, user.Login.Trim());
        if (duplicate is not null && duplicate.Id != user.Id)
            throw new ValidationException($"Пользователь с логином «{user.Login.Trim()}» уже существует.");

        if (existing.Role == UserRole.Admin && existing.IsActive &&
            (user.Role != UserRole.Admin || !user.IsActive) && CountActiveAdmins(connection, tx) <= 1)
            throw new ValidationException("Нельзя заблокировать или лишить прав последнего активного администратора.");

        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            UPDATE Users
            SET Login = $login, FullName = $fullName, RoleId = $roleId, IsActive = $isActive
            WHERE Id = $id;
            """;
        cmd.Parameters.AddWithValue("$login", user.Login.Trim());
        cmd.Parameters.AddWithValue("$fullName", user.FullName.Trim());
        cmd.Parameters.AddWithValue("$roleId", GetRoleId(connection, tx, user.Role));
        cmd.Parameters.AddWithValue("$isActive", user.IsActive ? 1 : 0);
        cmd.Parameters.AddWithValue("$id", user.Id);
        cmd.ExecuteNonQuery();

        tx.Commit();
        user.Login = user.Login.Trim();
        user.FullName = user.FullName.Trim();
    }

    public void SetActive(int userId, bool isActive)
    {
        using var connection = _db.CreateConnection();
        using var tx = connection.BeginTransaction();
        var user = GetById(connection, tx, userId)
            ?? throw new ValidationException("Пользователь не найден.");

        if (!isActive && user.Role == UserRole.Admin && user.IsActive && CountActiveAdmins(connection, tx) <= 1)
            throw new ValidationException("Нельзя заблокировать последнего активного администратора.");

        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "UPDATE Users SET IsActive = $active WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$active", isActive ? 1 : 0);
        cmd.Parameters.AddWithValue("$id", userId);
        cmd.ExecuteNonQuery();
        tx.Commit();
    }

    public void ChangePassword(int userId, string newPassword)
    {
        InputValidator.ValidatePassword(newPassword);
        var (hash, salt) = PasswordHasher.HashPassword(newPassword);

        using var connection = _db.CreateConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE Users SET PasswordHash = $hash, Salt = $salt WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$hash", hash);
        cmd.Parameters.AddWithValue("$salt", salt);
        cmd.Parameters.AddWithValue("$id", userId);
        if (cmd.ExecuteNonQuery() == 0)
            throw new ValidationException("Пользователь не найден.");
    }

    public int CountActiveAdmins()
    {
        using var connection = _db.CreateConnection();
        return CountActiveAdmins(connection, null);
    }

    private static int CountActiveAdmins(SqliteConnection connection, SqliteTransaction? tx)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            SELECT COUNT(*) FROM Users u
            JOIN Roles r ON r.Id = u.RoleId
            WHERE r.Code = 'Admin' AND u.IsActive = 1;
            """;
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static User? GetByLogin(SqliteConnection connection, string login)
        => GetByLogin(connection, null, login);

    private static User? GetByLogin(SqliteConnection connection, SqliteTransaction? tx, string login)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            SELECT u.Id, u.Login, u.PasswordHash, u.Salt, u.FullName, u.RoleId, u.IsActive, u.CreatedAt, r.Code AS RoleCode
            FROM Users u
            JOIN Roles r ON r.Id = u.RoleId
            WHERE u.Login = $login COLLATE NOCASE;
            """;
        cmd.Parameters.AddWithValue("$login", login);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? Map(reader) : null;
    }

    private static User? GetById(SqliteConnection connection, SqliteTransaction? tx, int id)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            SELECT u.Id, u.Login, u.PasswordHash, u.Salt, u.FullName, u.RoleId, u.IsActive, u.CreatedAt, r.Code AS RoleCode
            FROM Users u
            JOIN Roles r ON r.Id = u.RoleId
            WHERE u.Id = $id;
            """;
        cmd.Parameters.AddWithValue("$id", id);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? Map(reader) : null;
    }

    private static int GetRoleId(SqliteConnection connection, UserRole role)
        => GetRoleId(connection, null, role);

    private static int GetRoleId(SqliteConnection connection, SqliteTransaction? tx, UserRole role)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT Id FROM Roles WHERE Code = $code;";
        cmd.Parameters.AddWithValue("$code", role.ToString());
        var value = cmd.ExecuteScalar();
        if (value is null || value is DBNull)
            throw new ValidationException($"Роль «{role}» не найдена в справочнике.");
        return Convert.ToInt32(value);
    }

    private static User Map(SqliteDataReader reader) => new()
    {
        Id = DbValue.Int(reader, "Id"),
        Login = DbValue.Text(reader, "Login"),
        PasswordHash = DbValue.Text(reader, "PasswordHash"),
        Salt = DbValue.Text(reader, "Salt"),
        FullName = DbValue.Text(reader, "FullName"),
        RoleId = DbValue.Int(reader, "RoleId"),
        Role = EnumDisplay.ParseRole(DbValue.Text(reader, "RoleCode")),
        IsActive = DbValue.Bool(reader, "IsActive"),
        CreatedAt = DbValue.FromDb(DbValue.Text(reader, "CreatedAt"))
    };
}
