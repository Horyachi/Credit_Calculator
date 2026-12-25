using System.Text.Json;
using NPK.CreditCalculator.Core;
using NPK.CreditCalculator.Data;
using Xunit;

namespace NPK.CreditCalculator.Tests;

public class UserRepositoryTests
{
    [Fact]
    public void Initialize_SeedsRolesUsersBanksAndPrograms()
    {
        using var db = new TestDb();

        var users = db.Users.GetAll();
        Assert.Equal(3, users.Count);
        Assert.Contains(users, u => u.Login == "admin" && u.Role == UserRole.Admin);
        Assert.Contains(users, u => u.Login == "manager" && u.Role == UserRole.Manager);
        Assert.Contains(users, u => u.Login == "client" && u.Role == UserRole.Client);
        Assert.True(db.Programs.GetAll().Count >= 12);
        Assert.True(db.Programs.GetBankNames().Count >= 8);
    }

    [Fact]
    public void Authenticate_ValidCredentials_ReturnsUserWithRole()
    {
        using var db = new TestDb();
        var result = db.Users.Authenticate("admin", "admin123");

        Assert.True(result.Success);
        Assert.NotNull(result.User);
        Assert.Equal(UserRole.Admin, result.User!.Role);
        Assert.Equal("admin", result.User.Login);
    }

    [Fact]
    public void Authenticate_LoginIsCaseInsensitive()
    {
        using var db = new TestDb();
        Assert.True(db.Users.Authenticate("ADMIN", "admin123").Success);
    }

    [Theory]
    [InlineData("admin", "wrong")]
    [InlineData("unknown", "admin123")]
    [InlineData("", "admin123")]
    [InlineData("admin", "")]
    public void Authenticate_InvalidCredentials_ReturnsFailure(string login, string password)
    {
        using var db = new TestDb();
        var result = db.Users.Authenticate(login, password);

        Assert.False(result.Success);
        Assert.Null(result.User);
        Assert.NotEmpty(result.Error);
    }

    [Fact]
    public void Authenticate_BlockedUser_ReturnsFailure()
    {
        using var db = new TestDb();
        var client = db.Users.GetAll().Single(u => u.Login == "client");
        db.Users.SetActive(client.Id, false);

        var result = db.Users.Authenticate("client", "client123");
        Assert.False(result.Success);
        Assert.Contains("заблокирована", result.Error);
    }

    [Fact]
    public void Add_HashesPasswordAndAllowsAuthentication()
    {
        using var db = new TestDb();
        var user = db.Users.Add(new User { Login = "new.user", FullName = "Новый Пользователь", Role = UserRole.Manager, IsActive = true }, "qwerty1");

        Assert.True(user.Id > 0);
        Assert.NotEqual("qwerty1", user.PasswordHash);
        Assert.True(db.Users.Authenticate("new.user", "qwerty1").Success);
        Assert.Equal(UserRole.Manager, db.Users.Authenticate("new.user", "qwerty1").User!.Role);
    }

    [Fact]
    public void Add_DuplicateLogin_ThrowsValidationException()
    {
        using var db = new TestDb();
        var user = new User { Login = "ADMIN", FullName = "Дубликат", Role = UserRole.Client };
        Assert.Throws<ValidationException>(() => db.Users.Add(user, "123456"));
    }

    [Theory]
    [InlineData("x", "Имя", "123456")]
    [InlineData("valid.login", "", "123456")]
    [InlineData("valid.login", "Имя", "123")]
    public void Add_InvalidData_ThrowsValidationException(string login, string fullName, string password)
    {
        using var db = new TestDb();
        var user = new User { Login = login, FullName = fullName, Role = UserRole.Client };
        Assert.Throws<ValidationException>(() => db.Users.Add(user, password));
    }

    [Fact]
    public void Update_ChangesRoleAndName()
    {
        using var db = new TestDb();
        var client = db.Users.GetAll().Single(u => u.Login == "client");
        client.FullName = "Кузнецова Мария Петровна";
        client.Role = UserRole.Manager;

        db.Users.Update(client);
        var updated = db.Users.GetById(client.Id)!;

        Assert.Equal("Кузнецова Мария Петровна", updated.FullName);
        Assert.Equal(UserRole.Manager, updated.Role);
    }

    [Fact]
    public void Update_DuplicateLogin_Throws()
    {
        using var db = new TestDb();
        var client = db.Users.GetAll().Single(u => u.Login == "client");
        client.Login = "manager";
        Assert.Throws<ValidationException>(() => db.Users.Update(client));
    }

    [Fact]
    public void Update_LastActiveAdminCannotBeDemotedOrBlocked()
    {
        using var db = new TestDb();
        var admin = db.Users.GetAll().Single(u => u.Login == "admin");

        admin.Role = UserRole.Manager;
        Assert.Throws<ValidationException>(() => db.Users.Update(admin));

        admin.Role = UserRole.Admin;
        admin.IsActive = false;
        Assert.Throws<ValidationException>(() => db.Users.Update(admin));

        Assert.Throws<ValidationException>(() => db.Users.SetActive(admin.Id, false));
    }

    [Fact]
    public void Update_AdminCanBeDemotedWhenAnotherAdminExists()
    {
        using var db = new TestDb();
        var admin = db.Users.GetAll().Single(u => u.Login == "admin");
        db.Users.Add(new User { Login = "admin2", FullName = "Второй Администратор", Role = UserRole.Admin }, "admin234");

        admin.IsActive = false;
        db.Users.Update(admin);

        Assert.False(db.Users.GetById(admin.Id)!.IsActive);
    }

    [Fact]
    public void ChangePassword_InvalidatesOldPassword()
    {
        using var db = new TestDb();
        var client = db.Users.GetAll().Single(u => u.Login == "client");

        db.Users.ChangePassword(client.Id, "newpass123");

        Assert.False(db.Users.Authenticate("client", "client123").Success);
        Assert.True(db.Users.Authenticate("client", "newpass123").Success);
    }

    [Fact]
    public void ChangePassword_TooShort_Throws()
    {
        using var db = new TestDb();
        var client = db.Users.GetAll().Single(u => u.Login == "client");
        Assert.Throws<ValidationException>(() => db.Users.ChangePassword(client.Id, "123"));
    }
}

public class ProgramRepositoryTests
{
    [Fact]
    public void Add_NewProgramWithNewBank_CreatesBankAndProgram()
    {
        using var db = new TestDb();
        var program = new CreditProgram
        {
            BankName = "Тестовый Банк",
            Name = "Тестовая программа",
            Type = ProgramType.Consumer,
            RateMin = 14.5m, RateMax = 19.5m,
            MinAmount = 50_000m, MaxAmount = 1_500_000m,
            MinTermMonths = 6, MaxTermMonths = 60,
            CommissionPercent = 1m,
            Notes = "Создано в тесте"
        };

        var saved = db.Programs.Add(program);

        Assert.True(saved.Id > 0);
        Assert.True(saved.BankId > 0);
        Assert.Contains("Тестовый Банк", db.Programs.GetBankNames());
        Assert.Equal(14.5m, db.Programs.GetById(saved.Id)!.RateMin);
    }

    [Fact]
    public void Add_DuplicateProgramInSameBank_ThrowsValidationException()
    {
        using var db = new TestDb();
        var existing = db.Programs.GetAll().First();
        var duplicate = new CreditProgram
        {
            BankName = existing.BankName, Name = existing.Name, Type = ProgramType.Consumer,
            RateMin = 10m, RateMax = 12m, MinAmount = 50_000m, MaxAmount = 1_000_000m, MinTermMonths = 6, MaxTermMonths = 60
        };
        Assert.Throws<ValidationException>(() => db.Programs.Add(duplicate));
    }

    [Fact]
    public void Update_ChangesProgramFields()
    {
        using var db = new TestDb();
        var program = db.Programs.GetAll().First();
        program.RateMin = 12.5m;
        program.RateMax = 16.5m;
        program.Name += " (обновлено)";

        db.Programs.Update(program);
        var updated = db.Programs.GetById(program.Id)!;

        Assert.Equal(12.5m, updated.RateMin);
        Assert.Equal(16.5m, updated.RateMax);
        Assert.EndsWith("(обновлено)", updated.Name);
    }

    [Fact]
    public void Delete_RemovesProgramAndKeepsBank()
    {
        using var db = new TestDb();
        var program = db.Programs.GetAll().First();
        var banksBefore = db.Programs.GetBankNames().Count;

        Assert.True(db.Programs.Delete(program.Id));
        Assert.Null(db.Programs.GetById(program.Id));
        Assert.Equal(banksBefore, db.Programs.GetBankNames().Count);
        Assert.False(db.Programs.Delete(program.Id));
    }

    [Fact]
    public void ExportImport_RoundTrip_UpdatesExistingAndAddsNew()
    {
        using var db = new TestDb();
        var json = db.Programs.ExportToJson();
        var items = JsonSerializer.Deserialize<List<ProgramImportItem>>(json)!;
        var count = items.Count;

        items[0].RateMin += 0.5m;
        items.Add(new ProgramImportItem
        {
            Bank = "Новый Импорт Банк", Name = "Импортированная программа", Type = "Потребительский кредит",
            RateMin = 16m, RateMax = 20m, MinAmount = 100_000m, MaxAmount = 2_000_000m,
            MinTermMonths = 12, MaxTermMonths = 60, IsActive = true
        });
        var modifiedJson = JsonSerializer.Serialize(items);

        var result = db.Programs.ImportFromJson(modifiedJson);

        Assert.Empty(result.Errors);
        Assert.Equal(count, result.Updated);
        Assert.Equal(1, result.Added);
        Assert.Equal(count + 1, db.Programs.GetAll().Count);
        Assert.Contains(db.Programs.GetAll(), p => p.Name == "Импортированная программа" && p.BankName == "Новый Импорт Банк");
    }

    [Fact]
    public void Import_InvalidJson_ReturnsError()
    {
        using var db = new TestDb();
        var result = db.Programs.ImportFromJson("{not valid json");
        Assert.Single(result.Errors);
        Assert.Equal(0, result.Total);
    }

    [Fact]
    public void Import_InvalidRows_CollectsErrorsAndSkipsInvalid()
    {
        using var db = new TestDb();
        var json = """
        [
          {"Bank":"Банк 1","Name":"Корректная","Type":"Consumer","RateMin":15,"RateMax":20,"MinAmount":50000,"MaxAmount":1000000,"MinTermMonths":6,"MaxTermMonths":60},
          {"Bank":"Банк 2","Name":"Некорректная","Type":"Consumer","RateMin":30,"RateMax":20,"MinAmount":50000,"MaxAmount":1000000,"MinTermMonths":6,"MaxTermMonths":60},
          {"Bank":"Банк 3","Name":"Неизвестный тип","Type":"Лизинг","RateMin":15,"RateMax":20,"MinAmount":50000,"MaxAmount":1000000,"MinTermMonths":6,"MaxTermMonths":60}
        ]
        """;
        var result = db.Programs.ImportFromJson(json);

        Assert.Equal(1, result.Added);
        Assert.Equal(2, result.Errors.Count);
        Assert.Equal(1, result.Total);
    }
}

public class CalculationRepositoryTests
{
    [Fact]
    public void AddAndGetById_PersistsFieldsAndSchedule()
    {
        using var db = new TestDb();
        var saved = db.SaveSample(program: db.Programs.GetAll().First(p => p.BankName.Contains("Сбербанк")),
            title: "Семейный бюджет");

        Assert.True(saved.Id > 0);
        var loaded = db.Calculations.GetById(saved.Id)!;
        Assert.Equal("Семейный бюджет", loaded.Title);
        Assert.Equal(500_000m, loaded.Amount);
        Assert.Equal(36, loaded.Schedule.Count);
        Assert.Equal(0m, loaded.Schedule[^1].RemainingDebt);
        Assert.Contains("Кузнецова", loaded.UserName);
        Assert.Equal(PaymentType.Annuity, loaded.PaymentType);
        Assert.Equal(saved.OverpaymentMin, loaded.OverpaymentMin);
    }

    [Fact]
    public void GetAll_FiltersByUserAndOrdersNewestFirst()
    {
        using var db = new TestDb();
        var client = db.Users.GetAll().Single(u => u.Login == "client");
        var manager = db.Users.GetAll().Single(u => u.Login == "manager");
        var first = db.SaveSample(client, null, "Первый");
        var second = db.SaveSample(client, null, "Второй");
        var third = db.SaveSample(manager, null, "Третий");

        var all = db.Calculations.GetAll();
        var clientOnly = db.Calculations.GetAll(client.Id);
        var managerOnly = db.Calculations.GetAll(manager.Id);

        Assert.Equal(3, all.Count);
        Assert.Equal(2, clientOnly.Count);
        Assert.Single(managerOnly);
        Assert.DoesNotContain(managerOnly, c => c.Id == first.Id || c.Id == second.Id);
        Assert.Equal(third.Id, all[0].Id);
    }

    [Fact]
    public void Delete_RemovesCalculationAndScheduleRows()
    {
        using var db = new TestDb();
        var saved = db.SaveSample();

        Assert.True(db.Calculations.Delete(saved.Id));
        Assert.Null(db.Calculations.GetById(saved.Id));
        Assert.False(db.Calculations.Delete(saved.Id));
    }

    [Fact]
    public void DeletingProgram_SetsCalculationProgramIdToNull()
    {
        using var db = new TestDb();
        var program = db.Programs.GetAll().First();
        var saved = db.SaveSample(program: program);
        Assert.Equal(program.Id, saved.ProgramId);

        db.Programs.Delete(program.Id);

        var loaded = db.Calculations.GetById(saved.Id)!;
        Assert.Null(loaded.ProgramId);
        Assert.Equal(program.Name, loaded.ProgramName);
    }

    [Fact]
    public void DeleteUser_SetsCalculationUserIdToNull()
    {
        using var db = new TestDb();
        var client = db.Users.GetAll().Single(u => u.Login == "client");
        var saved = db.SaveSample(client);

        using (var connection = db.Context.CreateConnection())
        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "DELETE FROM Users WHERE Id = $id;";
            cmd.Parameters.AddWithValue("$id", client.Id);
            cmd.ExecuteNonQuery();
        }

        var loaded = db.Calculations.GetById(saved.Id)!;
        Assert.Null(loaded.UserId);
        Assert.Equal("Система", loaded.UserName);
    }

    [Fact]
    public void Database_PersistsDataAfterReopen()
    {
        using var db = new TestDb();
        var saved = db.SaveSample();
        var secondContext = new DatabaseContext(db.Context.DatabasePath);
        var repo = new CalculationRepository(secondContext);
        var loaded = repo.GetById(saved.Id);

        Assert.NotNull(loaded);
        Assert.Equal(saved.Title, loaded!.Title);
        Assert.Equal(36, loaded.Schedule.Count);
    }
}
