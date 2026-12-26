using Npgsql;
using CreditCalculator.Core;

namespace CreditCalculator.Data;

/// <summary>Создание базы данных PostgreSQL, схемы и загрузка демонстрационных данных.</summary>
public sealed class DatabaseInitializer
{
    private readonly DatabaseContext _db;

    public DatabaseInitializer(DatabaseContext db) => _db = db;

    public void Initialize(bool seedDemoData = true, bool reset = false)
    {
        EnsureDatabaseExists();

        using var connection = _db.CreateConnection();

        if (reset)
        {
            using var drop = connection.CreateCommand();
            drop.CommandText = """
                DROP TABLE IF EXISTS "ScheduleRows", "Calculations", "CreditPrograms", "Banks", "Users", "Roles" CASCADE;
                """;
            drop.ExecuteNonQuery();
        }

        using (var command = connection.CreateCommand())
        {
            command.CommandText = SchemaSql;
            command.ExecuteNonQuery();
        }

        if (!seedDemoData)
            return;

        SeedRolesAndUsers(connection);
        SeedBanksAndPrograms(connection);
    }

    private void EnsureDatabaseExists()
    {
        var builder = new NpgsqlConnectionStringBuilder(_db.ConnectionString);
        var database = string.IsNullOrWhiteSpace(builder.Database) ? "credit_calculator" : builder.Database!;
        builder.Database = "postgres";
        builder.Pooling = false;

        using var admin = new NpgsqlConnection(builder.ConnectionString);
        admin.Open();

        using (var check = admin.CreateCommand())
        {
            check.CommandText = "SELECT 1 FROM pg_database WHERE datname = @name;";
            check.Parameters.AddWithValue("name", database);
            if (check.ExecuteScalar() is not null)
                return;
        }

        using var create = admin.CreateCommand();
        create.CommandText = "CREATE DATABASE \"" + database.Replace("\"", "\"\"") + "\" ENCODING 'UTF8';";
        try
        {
            create.ExecuteNonQuery();
        }
        catch (PostgresException ex) when (ex.SqlState == "42P04")
        {
            // База уже создана другим процессом — это нормально.
        }
    }

    private static void SeedRolesAndUsers(NpgsqlConnection connection)
    {
        using var check = connection.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM \"Users\";";
        if (Convert.ToInt32(check.ExecuteScalar()) > 0)
            return;

        using var tx = connection.BeginTransaction();

        using (var roles = connection.CreateCommand())
        {
            roles.Transaction = tx;
            roles.CommandText = """
                INSERT INTO "Roles" ("Code", "Name") VALUES
                    ('Admin', 'Администратор'),
                    ('Manager', 'Менеджер'),
                    ('Client', 'Клиент')
                ON CONFLICT ("Code") DO NOTHING;
                """;
            roles.ExecuteNonQuery();
        }

        var users = new (string Login, string Password, string FullName, string RoleCode)[]
        {
            ("admin", "admin123", "Рогов Дмитрий Дмитриевич", "Admin"),
            ("manager", "manager123", "Смирнов Алексей Петрович", "Manager"),
            ("client", "client123", "Кузнецова Мария Сергеевна", "Client")
        };

        foreach (var user in users)
        {
            var (hash, salt) = PasswordHasher.HashPassword(user.Password);
            using var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO "Users" ("Login", "PasswordHash", "Salt", "FullName", "RoleId", "IsActive", "CreatedAt")
                VALUES (@login, @hash, @salt, @fullName, (SELECT "Id" FROM "Roles" WHERE "Code" = @roleCode), TRUE, @createdAt);
                """;
            cmd.Parameters.AddWithValue("login", user.Login);
            cmd.Parameters.AddWithValue("hash", hash);
            cmd.Parameters.AddWithValue("salt", salt);
            cmd.Parameters.AddWithValue("fullName", user.FullName);
            cmd.Parameters.AddWithValue("roleCode", user.RoleCode);
            cmd.Parameters.AddWithValue("createdAt", DbValue.Date(DateTime.Now));
            cmd.ExecuteNonQuery();
        }

        tx.Commit();
    }

    private static void SeedBanksAndPrograms(NpgsqlConnection connection)
    {
        using var check = connection.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM \"CreditPrograms\";";
        if (Convert.ToInt32(check.ExecuteScalar()) > 0)
            return;

        using var tx = connection.BeginTransaction();

        var banks = new (string Name, string License, string Website)[]
        {
            ("ПАО Сбербанк", "№ 1481", "https://www.sberbank.ru"),
            ("Банк ВТБ (ПАО)", "№ 1000", "https://www.vtb.ru"),
            ("АО «Альфа-Банк»", "№ 1326", "https://alfabank.ru"),
            ("Банк ГПБ (АО)", "№ 354", "https://www.gazprombank.ru"),
            ("ПАО РОСБАНК", "№ 2272", "https://www.rosbank.ru"),
            ("ПАО «Совкомбанк»", "№ 963", "https://sovcombank.ru"),
            ("АО «Почта Банк»", "№ 2766", "https://www.pochtabank.ru"),
            ("ПАО «МТС Банк»", "№ 2268", "https://www.mtsbank.ru")
        };

        var bankIds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var bank in banks)
        {
            using var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO "Banks" ("Name", "LicenseNumber", "Website", "City", "IsActive")
                VALUES (@name, @license, @website, 'Пермь', TRUE)
                RETURNING "Id";
                """;
            cmd.Parameters.AddWithValue("name", bank.Name);
            cmd.Parameters.AddWithValue("license", bank.License);
            cmd.Parameters.AddWithValue("website", bank.Website);
            bankIds[bank.Name] = Convert.ToInt32(cmd.ExecuteScalar());
        }

        var programs = new (string Bank, string Name, ProgramType Type, decimal RateMin, decimal RateMax,
            decimal MinAmount, decimal MaxAmount, int MinTerm, int MaxTerm, decimal Commission, bool Insurance,
            string Url, string Notes)[]
        {
            ("ПАО Сбербанк", "Потребительский кредит «Наличными»", ProgramType.Consumer, 19.9m, 24.9m,
                50_000m, 5_000_000m, 12, 60, 0m, false, "https://www.sberbank.ru/ru/person/credits/money",
                "Решение по заявке за несколько минут; подтверждение дохода не обязательно."),
            ("ПАО Сбербанк", "Автокредит «Новый автомобиль»", ProgramType.Auto, 17.5m, 22.5m,
                300_000m, 6_000_000m, 12, 84, 0m, true, "https://www.sberbank.ru/ru/person/credits/auto",
                "Требуется страхование КАСКО; первоначальный взнос от 20%."),
            ("ПАО Сбербанк", "Рефинансирование «Снижение платежа»", ProgramType.Refinance, 18.9m, 24.9m,
                100_000m, 5_000_000m, 12, 60, 0m, false, "https://www.sberbank.ru/ru/person/credits/refinance",
                "Объединение до пяти кредитов в один с уменьшением ежемесячного платежа."),
            ("Банк ВТБ (ПАО)", "Кредит наличными «Универсальный»", ProgramType.Consumer, 18.5m, 25.9m,
                50_000m, 7_000_000m, 6, 84, 0m, false, "https://www.vtb.ru/personal/kredity/",
                "Возможность выбора даты платежа и досрочного погашения без комиссий."),
            ("Банк ВТБ (ПАО)", "Ипотека «Семейная»", ProgramType.Mortgage, 6.0m, 6.5m,
                1_000_000m, 12_000_000m, 12, 360, 0m, true, "https://www.vtb.ru/personal/ipoteka/",
                "Государственная программа для семей с детьми; требуется страхование недвижимости."),
            ("АО «Альфа-Банк»", "Кредит наличными «Без справок»", ProgramType.Consumer, 18.9m, 26.9m,
                50_000m, 3_000_000m, 12, 60, 0m, false, "https://alfabank.ru/get-money/credits/cash/",
                "Упрощённое оформление по паспорту; ставка зависит от кредитной истории."),
            ("АО «Альфа-Банк»", "Рефинансирование «Снижение ставки»", ProgramType.Refinance, 17.9m, 24.9m,
                100_000m, 3_000_000m, 12, 60, 0m, false, "https://alfabank.ru/get-money/credits/refinance/",
                "Рефинансирование кредитов сторонних банков и кредитных карт."),
            ("Банк ГПБ (АО)", "Кредит наличными «Прайм»", ProgramType.Consumer, 18.9m, 23.9m,
                100_000m, 5_000_000m, 12, 84, 0m, false, "https://www.gazprombank.ru/personal/credits/",
                "Для зарплатных клиентов и клиентов категории «Премиум» действуют льготные условия."),
            ("ПАО РОСБАНК", "Автокредит «АвтоПлюс»", ProgramType.Auto, 18.5m, 24.5m,
                200_000m, 4_000_000m, 12, 84, 0m, true, "https://www.rosbank.ru/auto/",
                "Одобрение по двум документам; страхование КАСКО обязательно."),
            ("ПАО «Совкомбанк»", "Кредит наличными «Выгодный»", ProgramType.Consumer, 20.9m, 28.9m,
                30_000m, 2_000_000m, 12, 60, 0m, false, "https://sovcombank.ru/credits/cash-loans",
                "Доступен клиентам с небольшой кредитной историей; есть программа с залогом."),
            ("АО «Почта Банк»", "Кредит наличными «Почтовый»", ProgramType.Consumer, 21.9m, 27.9m,
                50_000m, 2_000_000m, 12, 60, 0m, false, "https://www.pochtabank.ru/credits",
                "Оформление в отделениях Почты России; решение за 15 минут."),
            ("ПАО «МТС Банк»", "Кредит наличными «Онлайн»", ProgramType.Consumer, 19.5m, 26.5m,
                30_000m, 3_000_000m, 12, 60, 0m, false, "https://www.mtsbank.ru/chastnym-licam/kredity/",
                "Полностью дистанционное оформление; деньги на карту любого банка."),
            ("ПАО Сбербанк", "Потребительский кредит «С комиссией»", ProgramType.Consumer, 16.9m, 21.9m,
                50_000m, 3_000_000m, 12, 60, 1.5m, false, "https://www.sberbank.ru/ru/person/credits/money",
                "Демонстрация программы с единовременной комиссией 1,5% от суммы кредита.")
        };

        foreach (var p in programs)
        {
            using var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO "CreditPrograms"
                    ("BankId", "Name", "ProgramType", "RateMin", "RateMax", "MinAmount", "MaxAmount", "MinTermMonths", "MaxTermMonths",
                     "CommissionPercent", "InsuranceRequired", "WebsiteUrl", "IsActive", "UpdatedAt", "Notes")
                VALUES
                    (@bankId, @name, @type, @rateMin, @rateMax, @minAmount, @maxAmount, @minTerm, @maxTerm,
                     @commission, @insurance, @url, TRUE, @updatedAt, @notes);
                """;
            cmd.Parameters.AddWithValue("bankId", bankIds[p.Bank]);
            cmd.Parameters.AddWithValue("name", p.Name);
            cmd.Parameters.AddWithValue("type", p.Type.ToString());
            cmd.Parameters.AddWithValue("rateMin", p.RateMin);
            cmd.Parameters.AddWithValue("rateMax", p.RateMax);
            cmd.Parameters.AddWithValue("minAmount", p.MinAmount);
            cmd.Parameters.AddWithValue("maxAmount", p.MaxAmount);
            cmd.Parameters.AddWithValue("minTerm", p.MinTerm);
            cmd.Parameters.AddWithValue("maxTerm", p.MaxTerm);
            cmd.Parameters.AddWithValue("commission", p.Commission);
            cmd.Parameters.AddWithValue("insurance", p.Insurance);
            cmd.Parameters.AddWithValue("url", p.Url);
            cmd.Parameters.AddWithValue("updatedAt", DbValue.Date(DateTime.Now));
            cmd.Parameters.AddWithValue("notes", p.Notes);
            cmd.ExecuteNonQuery();
        }

        tx.Commit();
    }

    public const string SchemaSql = """
        CREATE TABLE IF NOT EXISTS "Roles" (
            "Id"    INTEGER GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
            "Code"  TEXT NOT NULL UNIQUE,
            "Name"  TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS "Users" (
            "Id"            INTEGER GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
            "Login"         TEXT NOT NULL,
            "PasswordHash"  TEXT NOT NULL,
            "Salt"          TEXT NOT NULL,
            "FullName"      TEXT NOT NULL,
            "RoleId"        INTEGER NOT NULL REFERENCES "Roles"("Id") ON DELETE RESTRICT,
            "IsActive"      BOOLEAN NOT NULL DEFAULT TRUE,
            "CreatedAt"     TIMESTAMP NOT NULL
        );
        CREATE UNIQUE INDEX IF NOT EXISTS "UX_Users_Login_Lower" ON "Users" (LOWER("Login"));

        CREATE TABLE IF NOT EXISTS "Banks" (
            "Id"             INTEGER GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
            "Name"           TEXT NOT NULL,
            "LicenseNumber"  TEXT NOT NULL DEFAULT '',
            "Website"        TEXT NOT NULL DEFAULT '',
            "City"           TEXT NOT NULL DEFAULT 'Пермь',
            "IsActive"       BOOLEAN NOT NULL DEFAULT TRUE
        );
        CREATE UNIQUE INDEX IF NOT EXISTS "UX_Banks_Name_Lower" ON "Banks" (LOWER("Name"));

        CREATE TABLE IF NOT EXISTS "CreditPrograms" (
            "Id"                 INTEGER GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
            "BankId"             INTEGER NOT NULL REFERENCES "Banks"("Id") ON DELETE CASCADE,
            "Name"               TEXT NOT NULL,
            "ProgramType"        TEXT NOT NULL CHECK ("ProgramType" IN ('Consumer', 'Auto', 'Mortgage', 'Refinance')),
            "RateMin"            NUMERIC(5,2) NOT NULL CHECK ("RateMin" >= 0 AND "RateMin" <= 100),
            "RateMax"            NUMERIC(5,2) NOT NULL CHECK ("RateMax" >= "RateMin" AND "RateMax" <= 100),
            "MinAmount"          NUMERIC(14,2) NOT NULL CHECK ("MinAmount" > 0),
            "MaxAmount"          NUMERIC(14,2) NOT NULL CHECK ("MaxAmount" >= "MinAmount"),
            "MinTermMonths"      INTEGER NOT NULL CHECK ("MinTermMonths" BETWEEN 1 AND 360),
            "MaxTermMonths"      INTEGER NOT NULL CHECK ("MaxTermMonths" >= "MinTermMonths" AND "MaxTermMonths" <= 360),
            "CommissionPercent"  NUMERIC(5,2) NOT NULL DEFAULT 0 CHECK ("CommissionPercent" BETWEEN 0 AND 100),
            "InsuranceRequired"  BOOLEAN NOT NULL DEFAULT FALSE,
            "WebsiteUrl"         TEXT NOT NULL DEFAULT '',
            "IsActive"           BOOLEAN NOT NULL DEFAULT TRUE,
            "UpdatedAt"          TIMESTAMP NOT NULL,
            "Notes"              TEXT NOT NULL DEFAULT ''
        );
        CREATE UNIQUE INDEX IF NOT EXISTS "UX_CreditPrograms_Bank_Name" ON "CreditPrograms" ("BankId", LOWER("Name"));

        CREATE TABLE IF NOT EXISTS "Calculations" (
            "Id"                    INTEGER GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
            "UserId"                INTEGER NULL REFERENCES "Users"("Id") ON DELETE SET NULL,
            "ProgramId"             INTEGER NULL REFERENCES "CreditPrograms"("Id") ON DELETE SET NULL,
            "Title"                 TEXT NOT NULL,
            "BankName"              TEXT NOT NULL DEFAULT '',
            "ProgramName"           TEXT NOT NULL DEFAULT '',
            "Amount"                NUMERIC(14,2) NOT NULL CHECK ("Amount" > 0),
            "TermMonths"            INTEGER NOT NULL CHECK ("TermMonths" BETWEEN 1 AND 360),
            "PaymentType"           TEXT NOT NULL CHECK ("PaymentType" IN ('Annuity', 'Differentiated')),
            "RateMin"               NUMERIC(5,2) NOT NULL,
            "RateMax"               NUMERIC(5,2) NOT NULL,
            "MonthlyPaymentMin"     NUMERIC(14,2) NOT NULL,
            "MonthlyPaymentMax"     NUMERIC(14,2) NOT NULL,
            "FirstPaymentMin"       NUMERIC(14,2) NOT NULL,
            "FirstPaymentMax"       NUMERIC(14,2) NOT NULL,
            "LastPaymentMin"        NUMERIC(14,2) NOT NULL,
            "LastPaymentMax"        NUMERIC(14,2) NOT NULL,
            "OverpaymentMin"        NUMERIC(14,2) NOT NULL,
            "OverpaymentMax"        NUMERIC(14,2) NOT NULL,
            "CommissionAmount"      NUMERIC(14,2) NOT NULL DEFAULT 0,
            "TotalCostMin"          NUMERIC(14,2) NOT NULL,
            "TotalCostMax"          NUMERIC(14,2) NOT NULL,
            "CreatedAt"             TIMESTAMP NOT NULL,
            "Comment"               TEXT NOT NULL DEFAULT ''
        );

        CREATE TABLE IF NOT EXISTS "ScheduleRows" (
            "Id"              INTEGER GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
            "CalculationId"   INTEGER NOT NULL REFERENCES "Calculations"("Id") ON DELETE CASCADE,
            "MonthNumber"     INTEGER NOT NULL CHECK ("MonthNumber" > 0),
            "Payment"         NUMERIC(14,2) NOT NULL,
            "PrincipalPart"   NUMERIC(14,2) NOT NULL,
            "InterestPart"    NUMERIC(14,2) NOT NULL,
            "RemainingDebt"   NUMERIC(14,2) NOT NULL,
            UNIQUE ("CalculationId", "MonthNumber")
        );

        CREATE INDEX IF NOT EXISTS "IX_CreditPrograms_BankId" ON "CreditPrograms"("BankId");
        CREATE INDEX IF NOT EXISTS "IX_Calculations_UserId" ON "Calculations"("UserId");
        CREATE INDEX IF NOT EXISTS "IX_Calculations_CreatedAt" ON "Calculations"("CreatedAt");
        CREATE INDEX IF NOT EXISTS "IX_ScheduleRows_CalculationId" ON "ScheduleRows"("CalculationId");
        CREATE INDEX IF NOT EXISTS "IX_Calculations_ProgramId" ON "Calculations"("ProgramId");
        """;
}
