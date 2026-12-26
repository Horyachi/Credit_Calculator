using System.Text.Json;
using Npgsql;
using CreditCalculator.Core;

namespace CreditCalculator.Data;

public sealed class ProgramImportItem
{
    public string Bank { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = "Consumer";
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
    public string Notes { get; set; } = string.Empty;
}

public sealed class ImportResult
{
    public int Added { get; set; }
    public int Updated { get; set; }
    public List<string> Errors { get; } = new();
    public int Total => Added + Updated;
}

public sealed class ProgramRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly DatabaseContext _db;

    public ProgramRepository(DatabaseContext db) => _db = db;

    public List<CreditProgram> GetAll(bool includeArchived = true)
    {
        using var connection = _db.CreateConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT p."Id", p."BankId", b."Name" AS "BankName", p."Name", p."ProgramType", p."RateMin", p."RateMax",
                   p."MinAmount", p."MaxAmount", p."MinTermMonths", p."MaxTermMonths", p."CommissionPercent",
                   p."InsuranceRequired", p."WebsiteUrl", p."IsActive", p."UpdatedAt", p."Notes"
            FROM "CreditPrograms" p
            JOIN "Banks" b ON b."Id" = p."BankId"
            """ + (includeArchived ? string.Empty : " WHERE p.\"IsActive\" = TRUE") + """

            ORDER BY LOWER(b."Name"), LOWER(p."Name");
            """;
        using var reader = cmd.ExecuteReader();
        var result = new List<CreditProgram>();
        while (reader.Read())
            result.Add(Map(reader));
        return result;
    }

    public CreditProgram? GetById(int id)
    {
        using var connection = _db.CreateConnection();
        return GetById(connection, null, id);
    }

    public List<string> GetBankNames()
    {
        using var connection = _db.CreateConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT \"Name\" FROM \"Banks\" ORDER BY LOWER(\"Name\");";
        using var reader = cmd.ExecuteReader();
        var names = new List<string>();
        while (reader.Read())
            names.Add(DbValue.Text(reader, "Name"));
        return names;
    }

    public CreditProgram Add(CreditProgram program)
    {
        InputValidator.ValidateProgram(program);
        using var connection = _db.CreateConnection();
        using var tx = connection.BeginTransaction();
        var bankId = ResolveBank(connection, tx, program);
        program.Name = program.Name.Trim();
        program.BankName = GetBankName(connection, tx, bankId);
        program.UpdatedAt = DateTime.Now;

        try
        {
            using var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO "CreditPrograms"
                    ("BankId", "Name", "ProgramType", "RateMin", "RateMax", "MinAmount", "MaxAmount", "MinTermMonths", "MaxTermMonths",
                     "CommissionPercent", "InsuranceRequired", "WebsiteUrl", "IsActive", "UpdatedAt", "Notes")
                VALUES
                    (@bankId, @name, @type, @rateMin, @rateMax, @minAmount, @maxAmount, @minTerm, @maxTerm,
                     @commission, @insurance, @url, @isActive, @updatedAt, @notes)
                RETURNING "Id";
                """;
            BindProgram(cmd, program, bankId);
            program.Id = Convert.ToInt32(cmd.ExecuteScalar());
            program.BankId = bankId;
            tx.Commit();
            return program;
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            throw new ValidationException($"Программа «{program.Name}» этого банка уже существует.");
        }
    }

    public void Update(CreditProgram program)
    {
        InputValidator.ValidateProgram(program);
        using var connection = _db.CreateConnection();
        using var tx = connection.BeginTransaction();
        _ = GetById(connection, tx, program.Id) ?? throw new ValidationException("Кредитная программа не найдена.");

        var bankId = ResolveBank(connection, tx, program);
        program.Name = program.Name.Trim();
        program.BankName = GetBankName(connection, tx, bankId);
        program.UpdatedAt = DateTime.Now;

        try
        {
            using var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                UPDATE "CreditPrograms" SET
                    "BankId" = @bankId, "Name" = @name, "ProgramType" = @type, "RateMin" = @rateMin, "RateMax" = @rateMax,
                    "MinAmount" = @minAmount, "MaxAmount" = @maxAmount, "MinTermMonths" = @minTerm, "MaxTermMonths" = @maxTerm,
                    "CommissionPercent" = @commission, "InsuranceRequired" = @insurance, "WebsiteUrl" = @url,
                    "IsActive" = @isActive, "UpdatedAt" = @updatedAt, "Notes" = @notes
                WHERE "Id" = @id;
                """;
            BindProgram(cmd, program, bankId);
            cmd.Parameters.AddWithValue("id", program.Id);
            cmd.ExecuteNonQuery();
            program.BankId = bankId;
            tx.Commit();
        }
        catch (PostgresException ex) when (ex.SqlState == "23505")
        {
            throw new ValidationException($"Программа «{program.Name}» этого банка уже существует.");
        }
    }

    public bool Delete(int id)
    {
        using var connection = _db.CreateConnection();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM \"CreditPrograms\" WHERE \"Id\" = @id;";
        cmd.Parameters.AddWithValue("id", id);
        return cmd.ExecuteNonQuery() > 0;
    }

    public string ExportToJson()
    {
        var items = GetAll().Select(p => new ProgramImportItem
        {
            Bank = p.BankName,
            Name = p.Name,
            Type = p.Type.ToRussian(),
            RateMin = p.RateMin,
            RateMax = p.RateMax,
            MinAmount = p.MinAmount,
            MaxAmount = p.MaxAmount,
            MinTermMonths = p.MinTermMonths,
            MaxTermMonths = p.MaxTermMonths,
            CommissionPercent = p.CommissionPercent,
            InsuranceRequired = p.InsuranceRequired,
            WebsiteUrl = p.WebsiteUrl,
            IsActive = p.IsActive,
            Notes = p.Notes
        }).ToList();
        return JsonSerializer.Serialize(items, JsonOptions);
    }

    public ImportResult ImportFromJson(string json)
    {
        var result = new ImportResult();
        List<ProgramImportItem>? items;
        try
        {
            items = JsonSerializer.Deserialize<List<ProgramImportItem>>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            result.Errors.Add($"Некорректный JSON: {ex.Message}");
            return result;
        }

        if (items is null || items.Count == 0)
        {
            result.Errors.Add("Файл не содержит кредитных программ.");
            return result;
        }

        var existing = GetAll();
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            try
            {
                var program = new CreditProgram
                {
                    BankName = (item.Bank ?? string.Empty).Trim(),
                    Name = (item.Name ?? string.Empty).Trim(),
                    Type = EnumDisplay.ParseProgramType(item.Type),
                    RateMin = item.RateMin,
                    RateMax = item.RateMax,
                    MinAmount = item.MinAmount,
                    MaxAmount = item.MaxAmount,
                    MinTermMonths = item.MinTermMonths,
                    MaxTermMonths = item.MaxTermMonths,
                    CommissionPercent = item.CommissionPercent,
                    InsuranceRequired = item.InsuranceRequired,
                    WebsiteUrl = (item.WebsiteUrl ?? string.Empty).Trim(),
                    IsActive = item.IsActive,
                    Notes = (item.Notes ?? string.Empty).Trim(),
                    UpdatedAt = DateTime.Now
                };
                InputValidator.ValidateProgram(program);

                var duplicate = existing.FirstOrDefault(p =>
                    p.BankName.Equals(program.BankName, StringComparison.OrdinalIgnoreCase) &&
                    p.Name.Equals(program.Name, StringComparison.OrdinalIgnoreCase));

                if (duplicate is null)
                {
                    var saved = Add(program);
                    existing.Add(saved);
                    result.Added++;
                }
                else
                {
                    program.Id = duplicate.Id;
                    Update(program);
                    result.Updated++;
                }
            }
            catch (Exception ex) when (ex is ValidationException or ArgumentException)
            {
                result.Errors.Add($"Строка {i + 1}: {ex.Message}");
            }
        }

        return result;
    }

    private static int ResolveBank(NpgsqlConnection connection, NpgsqlTransaction tx, CreditProgram program)
    {
        var bankName = (program.BankName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(bankName))
            throw new ValidationException("Укажите банк.");

        using (var find = connection.CreateCommand())
        {
            find.Transaction = tx;
            find.CommandText = "SELECT \"Id\" FROM \"Banks\" WHERE LOWER(\"Name\") = LOWER(@name) LIMIT 1;";
            find.Parameters.AddWithValue("name", bankName);
            var existing = find.ExecuteScalar();
            if (existing is not null && existing is not DBNull)
                return Convert.ToInt32(existing);
        }

        using var insert = connection.CreateCommand();
        insert.Transaction = tx;
        insert.CommandText = """
            INSERT INTO "Banks" ("Name", "City", "IsActive") VALUES (@name, 'Пермь', TRUE)
            RETURNING "Id";
            """;
        insert.Parameters.AddWithValue("name", bankName);
        return Convert.ToInt32(insert.ExecuteScalar());
    }

    private static string GetBankName(NpgsqlConnection connection, NpgsqlTransaction tx, int bankId)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT \"Name\" FROM \"Banks\" WHERE \"Id\" = @id;";
        cmd.Parameters.AddWithValue("id", bankId);
        return Convert.ToString(cmd.ExecuteScalar()) ?? string.Empty;
    }

    private static void BindProgram(NpgsqlCommand cmd, CreditProgram p, int bankId)
    {
        cmd.Parameters.AddWithValue("bankId", bankId);
        cmd.Parameters.AddWithValue("name", p.Name);
        cmd.Parameters.AddWithValue("type", p.Type.ToString());
        cmd.Parameters.AddWithValue("rateMin", p.RateMin);
        cmd.Parameters.AddWithValue("rateMax", p.RateMax);
        cmd.Parameters.AddWithValue("minAmount", p.MinAmount);
        cmd.Parameters.AddWithValue("maxAmount", p.MaxAmount);
        cmd.Parameters.AddWithValue("minTerm", p.MinTermMonths);
        cmd.Parameters.AddWithValue("maxTerm", p.MaxTermMonths);
        cmd.Parameters.AddWithValue("commission", p.CommissionPercent);
        cmd.Parameters.AddWithValue("insurance", p.InsuranceRequired);
        cmd.Parameters.AddWithValue("url", p.WebsiteUrl.Trim());
        cmd.Parameters.AddWithValue("isActive", p.IsActive);
        cmd.Parameters.AddWithValue("updatedAt", DbValue.Date(DateTime.Now));
        cmd.Parameters.AddWithValue("notes", (p.Notes ?? string.Empty).Trim());
    }

    private static CreditProgram? GetById(NpgsqlConnection connection, NpgsqlTransaction? tx, int id)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            SELECT p."Id", p."BankId", b."Name" AS "BankName", p."Name", p."ProgramType", p."RateMin", p."RateMax",
                   p."MinAmount", p."MaxAmount", p."MinTermMonths", p."MaxTermMonths", p."CommissionPercent",
                   p."InsuranceRequired", p."WebsiteUrl", p."IsActive", p."UpdatedAt", p."Notes"
            FROM "CreditPrograms" p
            JOIN "Banks" b ON b."Id" = p."BankId"
            WHERE p."Id" = @id;
            """;
        cmd.Parameters.AddWithValue("id", id);
        using var reader = cmd.ExecuteReader();
        return reader.Read() ? Map(reader) : null;
    }

    private static CreditProgram Map(NpgsqlDataReader r) => new()
    {
        Id = DbValue.Int(r, "Id"),
        BankId = DbValue.Int(r, "BankId"),
        BankName = DbValue.Text(r, "BankName"),
        Name = DbValue.Text(r, "Name"),
        Type = EnumDisplay.ParseProgramType(DbValue.Text(r, "ProgramType")),
        RateMin = DbValue.Decimal(r, "RateMin"),
        RateMax = DbValue.Decimal(r, "RateMax"),
        MinAmount = DbValue.Decimal(r, "MinAmount"),
        MaxAmount = DbValue.Decimal(r, "MaxAmount"),
        MinTermMonths = DbValue.Int(r, "MinTermMonths"),
        MaxTermMonths = DbValue.Int(r, "MaxTermMonths"),
        CommissionPercent = DbValue.Decimal(r, "CommissionPercent"),
        InsuranceRequired = DbValue.Bool(r, "InsuranceRequired"),
        WebsiteUrl = DbValue.Text(r, "WebsiteUrl"),
        IsActive = DbValue.Bool(r, "IsActive"),
        UpdatedAt = DbValue.Date(r, "UpdatedAt"),
        Notes = DbValue.Text(r, "Notes")
    };
}
