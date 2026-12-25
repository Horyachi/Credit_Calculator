using NPK.CreditCalculator.Core;
using NPK.CreditCalculator.Data;

namespace NPK.CreditCalculator.Tests;

internal sealed class TestDb : IDisposable
{
    private readonly string _folder;

    public DatabaseContext Context { get; }
    public UserRepository Users { get; }
    public ProgramRepository Programs { get; }
    public CalculationRepository Calculations { get; }

    public TestDb(bool seed = true)
    {
        _folder = Path.Combine(Path.GetTempPath(), "npk-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
        Context = new DatabaseContext(Path.Combine(_folder, "test.db"));
        new DatabaseInitializer(Context).Initialize(seed);
        Users = new UserRepository(Context);
        Programs = new ProgramRepository(Context);
        Calculations = new CalculationRepository(Context);
    }

    public Calculation SaveSample(User? user = null, CreditProgram? program = null, string? title = null)
    {
        user ??= Users.Authenticate("client", "client123").User!;
        program ??= Programs.GetAll().First();
        var result = FinancialCalculator.Calculate(500_000m, 36, program.RateMin, program.RateMax,
            PaymentType.Annuity, program.CommissionPercent, buildSchedules: true);
        var calc = CalculationFactory.Create(user.Id, user.FullName, program, title, 500_000m, 36,
            PaymentType.Annuity, program.RateMin, program.RateMax, program.CommissionPercent, result);
        return Calculations.Add(calc);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, recursive: true);
        }
        catch
        {
            // Временная папка может остаться занятой процессом SQLite — это не влияет на тесты.
        }
    }
}
