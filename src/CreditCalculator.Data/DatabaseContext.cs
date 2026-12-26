using System.Globalization;
using Npgsql;

namespace CreditCalculator.Data;

/// <summary>Подключение к базе данных PostgreSQL.</summary>
public sealed class DatabaseContext
{
    public string ConnectionString { get; }

    public DatabaseContext(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("Строка подключения к PostgreSQL не указана.", nameof(connectionString));

        ConnectionString = connectionString.Trim();
    }

    public NpgsqlConnection CreateConnection()
    {
        var connection = new NpgsqlConnection(ConnectionString);
        connection.Open();
        return connection;
    }
}

internal static class DbValue
{
    public static DateTime Date(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Unspecified);
    public static int Int(NpgsqlDataReader reader, string column)
        => reader[column] is DBNull ? 0 : Convert.ToInt32(reader[column], CultureInfo.InvariantCulture);
    public static int? NullableInt(NpgsqlDataReader reader, string column)
        => reader[column] is DBNull ? null : Convert.ToInt32(reader[column], CultureInfo.InvariantCulture);
    public static decimal Decimal(NpgsqlDataReader reader, string column)
        => reader[column] is DBNull ? 0m : Convert.ToDecimal(reader[column], CultureInfo.InvariantCulture);
    public static decimal? NullableDecimal(NpgsqlDataReader reader, string column)
        => reader[column] is DBNull ? null : Convert.ToDecimal(reader[column], CultureInfo.InvariantCulture);
    public static bool Bool(NpgsqlDataReader reader, string column)
        => reader[column] is not DBNull && Convert.ToBoolean(reader[column], CultureInfo.InvariantCulture);
    public static string Text(NpgsqlDataReader reader, string column)
        => reader[column] is DBNull ? string.Empty : Convert.ToString(reader[column], CultureInfo.InvariantCulture) ?? string.Empty;
    public static DateTime Date(NpgsqlDataReader reader, string column)
        => reader[column] is DBNull
            ? DateTime.MinValue
            : DateTime.SpecifyKind(Convert.ToDateTime(reader[column], CultureInfo.InvariantCulture), DateTimeKind.Unspecified);
}
