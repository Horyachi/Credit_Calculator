using Microsoft.Data.Sqlite;
using NPK.CreditCalculator.Core;

namespace NPK.CreditCalculator.Data;

public sealed class CalculationRepository
{
    private readonly DatabaseContext _db;

    public CalculationRepository(DatabaseContext db) => _db = db;

    public Calculation Add(Calculation calculation)
    {
        if (calculation is null) throw new ArgumentNullException(nameof(calculation));

        using var connection = _db.CreateConnection();
        using var tx = connection.BeginTransaction();

        using (var cmd = connection.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO Calculations
                    (UserId, ProgramId, Title, BankName, ProgramName, Amount, TermMonths, PaymentType, RateMin, RateMax,
                     MonthlyPaymentMin, MonthlyPaymentMax, FirstPaymentMin, FirstPaymentMax, LastPaymentMin, LastPaymentMax,
                     OverpaymentMin, OverpaymentMax, CommissionAmount, TotalCostMin, TotalCostMax, CreatedAt, Comment)
                VALUES
                    ($userId, $programId, $title, $bankName, $programName, $amount, $termMonths, $paymentType, $rateMin, $rateMax,
                     $monthlyMin, $monthlyMax, $firstMin, $firstMax, $lastMin, $lastMax,
                     $overpayMin, $overpayMax, $commission, $totalCostMin, $totalCostMax, $createdAt, $comment);
                SELECT last_insert_rowid();
                """;
            cmd.Parameters.AddWithValue("$userId", (object?)calculation.UserId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$programId", (object?)calculation.ProgramId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$title", calculation.Title);
            cmd.Parameters.AddWithValue("$bankName", calculation.BankName);
            cmd.Parameters.AddWithValue("$programName", calculation.ProgramName);
            cmd.Parameters.AddWithValue("$amount", DbValue.Money(calculation.Amount));
            cmd.Parameters.AddWithValue("$termMonths", calculation.TermMonths);
            cmd.Parameters.AddWithValue("$paymentType", calculation.PaymentType.ToString());
            cmd.Parameters.AddWithValue("$rateMin", DbValue.Money(calculation.RateMin));
            cmd.Parameters.AddWithValue("$rateMax", DbValue.Money(calculation.RateMax));
            cmd.Parameters.AddWithValue("$monthlyMin", DbValue.Money(calculation.MonthlyPaymentMin));
            cmd.Parameters.AddWithValue("$monthlyMax", DbValue.Money(calculation.MonthlyPaymentMax));
            cmd.Parameters.AddWithValue("$firstMin", DbValue.Money(calculation.FirstPaymentMin));
            cmd.Parameters.AddWithValue("$firstMax", DbValue.Money(calculation.FirstPaymentMax));
            cmd.Parameters.AddWithValue("$lastMin", DbValue.Money(calculation.LastPaymentMin));
            cmd.Parameters.AddWithValue("$lastMax", DbValue.Money(calculation.LastPaymentMax));
            cmd.Parameters.AddWithValue("$overpayMin", DbValue.Money(calculation.OverpaymentMin));
            cmd.Parameters.AddWithValue("$overpayMax", DbValue.Money(calculation.OverpaymentMax));
            cmd.Parameters.AddWithValue("$commission", DbValue.Money(calculation.CommissionAmount));
            cmd.Parameters.AddWithValue("$totalCostMin", DbValue.Money(calculation.TotalCostMin));
            cmd.Parameters.AddWithValue("$totalCostMax", DbValue.Money(calculation.TotalCostMax));
            cmd.Parameters.AddWithValue("$createdAt", DbValue.ToDb(calculation.CreatedAt));
            cmd.Parameters.AddWithValue("$comment", calculation.Comment ?? string.Empty);
            calculation.Id = Convert.ToInt32(cmd.ExecuteScalar());
        }

        foreach (var row in calculation.Schedule)
        {
            using var rowCmd = connection.CreateCommand();
            rowCmd.Transaction = tx;
            rowCmd.CommandText = """
                INSERT INTO ScheduleRows (CalculationId, MonthNumber, Payment, PrincipalPart, InterestPart, RemainingDebt)
                VALUES ($calcId, $month, $payment, $principal, $interest, $debt);
                """;
            rowCmd.Parameters.AddWithValue("$calcId", calculation.Id);
            rowCmd.Parameters.AddWithValue("$month", row.Month);
            rowCmd.Parameters.AddWithValue("$payment", DbValue.Money(row.Payment));
            rowCmd.Parameters.AddWithValue("$principal", DbValue.Money(row.PrincipalPart));
            rowCmd.Parameters.AddWithValue("$interest", DbValue.Money(row.InterestPart));
            rowCmd.Parameters.AddWithValue("$debt", DbValue.Money(row.RemainingDebt));
            rowCmd.ExecuteNonQuery();
        }

        tx.Commit();
        return calculation;
    }

    public List<Calculation> GetAll(int? userId = null)
    {
        using var connection = _db.CreateConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT c.Id, c.UserId, c.ProgramId, c.Title, c.BankName, c.ProgramName, c.Amount, c.TermMonths, c.PaymentType,
                   c.RateMin, c.RateMax, c.MonthlyPaymentMin, c.MonthlyPaymentMax, c.FirstPaymentMin, c.FirstPaymentMax,
                   c.LastPaymentMin, c.LastPaymentMax, c.OverpaymentMin, c.OverpaymentMax, c.CommissionAmount,
                   c.TotalCostMin, c.TotalCostMax, c.CreatedAt, c.Comment,
                   COALESCE(u.FullName, 'Система') AS UserName
            FROM Calculations c
            LEFT JOIN Users u ON u.Id = c.UserId
            """ + (userId.HasValue ? " WHERE c.UserId = $userId" : string.Empty) + """
            
            ORDER BY c.CreatedAt DESC, c.Id DESC;
            """;
        if (userId.HasValue)
            cmd.Parameters.AddWithValue("$userId", userId.Value);

        using var reader = cmd.ExecuteReader();
        var result = new List<Calculation>();
        while (reader.Read())
        {
            var item = Map(reader);
            item.UserName = DbValue.Text(reader, "UserName");
            result.Add(item);
        }
        return result;
    }

    public Calculation? GetById(int id)
    {
        using var connection = _db.CreateConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT Id, UserId, ProgramId, Title, BankName, ProgramName, Amount, TermMonths, PaymentType,
                   RateMin, RateMax, MonthlyPaymentMin, MonthlyPaymentMax, FirstPaymentMin, FirstPaymentMax,
                   LastPaymentMin, LastPaymentMax, OverpaymentMin, OverpaymentMax, CommissionAmount,
                   TotalCostMin, TotalCostMax, CreatedAt, Comment
            FROM Calculations
            WHERE Id = $id;
            """;
        cmd.Parameters.AddWithValue("$id", id);
        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            return null;

        var item = Map(reader);
        reader.Close();
        item.UserName = GetUserName(connection, item.UserId);

        using var rows = connection.CreateCommand();
        rows.CommandText = """
            SELECT MonthNumber, Payment, PrincipalPart, InterestPart, RemainingDebt
            FROM ScheduleRows
            WHERE CalculationId = $id
            ORDER BY MonthNumber;
            """;
        rows.Parameters.AddWithValue("$id", id);
        using var rowReader = rows.ExecuteReader();
        while (rowReader.Read())
        {
            item.Schedule.Add(new ScheduleRow
            {
                Month = DbValue.Int(rowReader, "MonthNumber"),
                Payment = DbValue.Decimal(rowReader, "Payment"),
                PrincipalPart = DbValue.Decimal(rowReader, "PrincipalPart"),
                InterestPart = DbValue.Decimal(rowReader, "InterestPart"),
                RemainingDebt = DbValue.Decimal(rowReader, "RemainingDebt")
            });
        }

        return item;
    }

    public bool Delete(int id)
    {
        using var connection = _db.CreateConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM Calculations WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        return cmd.ExecuteNonQuery() > 0;
    }

    private static string GetUserName(SqliteConnection connection, int? userId)
    {
        if (!userId.HasValue) return "Система";
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT FullName FROM Users WHERE Id = $id;";
        cmd.Parameters.AddWithValue("$id", userId.Value);
        return Convert.ToString(cmd.ExecuteScalar()) ?? "Пользователь удалён";
    }

    private static Calculation Map(SqliteDataReader r) => new()
    {
        Id = DbValue.Int(r, "Id"),
        UserId = DbValue.NullableInt(r, "UserId"),
        ProgramId = DbValue.NullableInt(r, "ProgramId"),
        Title = DbValue.Text(r, "Title"),
        BankName = DbValue.Text(r, "BankName"),
        ProgramName = DbValue.Text(r, "ProgramName"),
        Amount = DbValue.Decimal(r, "Amount"),
        TermMonths = DbValue.Int(r, "TermMonths"),
        PaymentType = EnumDisplay.ParsePaymentType(DbValue.Text(r, "PaymentType")),
        RateMin = DbValue.Decimal(r, "RateMin"),
        RateMax = DbValue.Decimal(r, "RateMax"),
        MonthlyPaymentMin = DbValue.Decimal(r, "MonthlyPaymentMin"),
        MonthlyPaymentMax = DbValue.Decimal(r, "MonthlyPaymentMax"),
        FirstPaymentMin = DbValue.Decimal(r, "FirstPaymentMin"),
        FirstPaymentMax = DbValue.Decimal(r, "FirstPaymentMax"),
        LastPaymentMin = DbValue.Decimal(r, "LastPaymentMin"),
        LastPaymentMax = DbValue.Decimal(r, "LastPaymentMax"),
        OverpaymentMin = DbValue.Decimal(r, "OverpaymentMin"),
        OverpaymentMax = DbValue.Decimal(r, "OverpaymentMax"),
        CommissionAmount = DbValue.Decimal(r, "CommissionAmount"),
        TotalCostMin = DbValue.Decimal(r, "TotalCostMin"),
        TotalCostMax = DbValue.Decimal(r, "TotalCostMax"),
        CreatedAt = DbValue.FromDb(DbValue.Text(r, "CreatedAt")),
        Comment = DbValue.Text(r, "Comment")
    };
}
