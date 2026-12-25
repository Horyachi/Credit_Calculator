using System.Globalization;
using Microsoft.Data.Sqlite;

namespace NPK.CreditCalculator.Data;

/// <summary>Подключение к локальной базе данных SQLite.</summary>
public sealed class DatabaseContext
{
    public string DatabasePath { get; }
    public string ConnectionString { get; }

    public DatabaseContext(string databasePath)
    {
        if (string.IsNullOrWhiteSpace(databasePath))
            throw new ArgumentException("Путь к базе данных не указан.", nameof(databasePath));

        DatabasePath = Path.GetFullPath(databasePath);
        var directory = Path.GetDirectoryName(DatabasePath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        ConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            ForeignKeys = true,
            Pooling = false
        }.ToString();
    }

    public SqliteConnection CreateConnection()
    {
        var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON;";
        pragma.ExecuteNonQuery();
        return connection;
    }
}

internal static class DbValue
{
    public static object Money(decimal value) => (double)value;
    public static decimal Decimal(SqliteDataReader reader, string column)
        => reader[column] is DBNull ? 0m : Convert.ToDecimal(reader[column], CultureInfo.InvariantCulture);
    public static decimal? NullableDecimal(SqliteDataReader reader, string column)
        => reader[column] is DBNull ? null : Convert.ToDecimal(reader[column], CultureInfo.InvariantCulture);
    public static int Int(SqliteDataReader reader, string column)
        => reader[column] is DBNull ? 0 : Convert.ToInt32(reader[column], CultureInfo.InvariantCulture);
    public static int? NullableInt(SqliteDataReader reader, string column)
        => reader[column] is DBNull ? null : Convert.ToInt32(reader[column], CultureInfo.InvariantCulture);
    public static bool Bool(SqliteDataReader reader, string column)
        => reader[column] is not DBNull && Convert.ToInt32(reader[column], CultureInfo.InvariantCulture) != 0;
    public static string Text(SqliteDataReader reader, string column)
        => reader[column] is DBNull ? string.Empty : Convert.ToString(reader[column], CultureInfo.InvariantCulture) ?? string.Empty;
    public static string ToDb(DateTime value) => value.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
    public static DateTime FromDb(string? value)
        => DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : DateTime.MinValue;
}
