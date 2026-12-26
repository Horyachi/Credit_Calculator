using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using CreditCalculator.App.Demo;
using CreditCalculator.App.Views;
using CreditCalculator.Data;

namespace CreditCalculator.App;

public partial class App : Application
{
    private const string DefaultConnectionString =
        "Host=localhost;Port=5432;Database=credit_calculator;Username=postgres;Password=postgres";

    public bool IsDemoMode { get; private set; }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        string? demoDir = null;
        string? connectionArg = null;
        for (var i = 0; i < e.Args.Length; i++)
        {
            if (e.Args[i] == "--demo" && i + 1 < e.Args.Length)
                demoDir = e.Args[++i];
            else if (e.Args[i] == "--connection" && i + 1 < e.Args.Length)
                connectionArg = e.Args[++i];
        }

        IsDemoMode = !string.IsNullOrWhiteSpace(demoDir);
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        try
        {
            var connectionString =
                connectionArg
                ?? Environment.GetEnvironmentVariable("CREDIT_DB_CONNECTION")
                ?? ReadConnectionStringFromSettings()
                ?? DefaultConnectionString;

            if (IsDemoMode)
            {
                var demoBuilder = new Npgsql.NpgsqlConnectionStringBuilder(connectionString);
                if (string.IsNullOrWhiteSpace(demoBuilder.Database) ||
                    demoBuilder.Database.Equals("credit_calculator", StringComparison.OrdinalIgnoreCase))
                {
                    demoBuilder.Database = "credit_calculator_demo";
                }
                connectionString = demoBuilder.ConnectionString;
            }

            var db = new DatabaseContext(connectionString);
            var initializer = new DatabaseInitializer(db);

            if (IsDemoMode)
            {
                initializer.Initialize(seedDemoData: true, reset: true);
                await DemoRunner.RunAsync(Path.GetFullPath(demoDir!), db);
                Shutdown(0);
                return;
            }

            initializer.Initialize(seedDemoData: true);
            RunLoginLoop(db);
        }
        catch (Exception ex)
        {
            if (IsDemoMode)
            {
                try
                {
                    Directory.CreateDirectory(demoDir!);
                    File.WriteAllText(Path.Combine(demoDir!, "demo_error.txt"), ex.ToString());
                }
                catch
                {
                    // ignore logging errors
                }
            }
            else
            {
                MessageBox.Show(
                    "Не удалось подключиться к базе данных PostgreSQL.\n\n" + ex.Message +
                    "\n\nПроверьте, что сервер PostgreSQL запущен, база credit_calculator доступна, " +
                    "а логин и пароль указаны в файле appsettings.json рядом с программой " +
                    "(или в переменной окружения CREDIT_DB_CONNECTION).",
                    "Ошибка подключения к PostgreSQL",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            Shutdown(1);
        }
    }

    private static string? ReadConnectionStringFromSettings()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
            if (!File.Exists(path))
                return null;

            using var document = JsonDocument.Parse(File.ReadAllText(path));
            if (document.RootElement.TryGetProperty("ConnectionStrings", out var connections) &&
                connections.TryGetProperty("PostgreSQL", out var value))
            {
                var result = value.GetString();
                return string.IsNullOrWhiteSpace(result) ? null : result;
            }
        }
        catch
        {
            // При ошибке чтения файла используем строку по умолчанию.
        }
        return null;
    }

    private void RunLoginLoop(DatabaseContext db)
    {
        while (true)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var login = new LoginWindow(db);
            if (login.ShowDialog() != true || login.AuthenticatedUser is null)
            {
                Shutdown(0);
                return;
            }

            var main = new MainWindow(login.AuthenticatedUser, db);
            MainWindow = main;
            login.Close();
            main.ShowDialog();

            if (!main.LogoutRequestedFlag)
            {
                Shutdown(0);
                return;
            }
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        if (IsDemoMode)
        {
            try
            {
                var dir = Path.Combine(Path.GetTempPath(), "credit-demo-crash");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "error.txt"), e.Exception.ToString());
            }
            catch
            {
                // ignore
            }
            return;
        }

        MessageBox.Show(
            "Произошла непредвиденная ошибка:\n" + e.Exception.Message +
            "\n\nЕсли ошибка повторяется, перезапустите приложение. Сохранённые данные находятся в базе PostgreSQL.",
            "Ошибка",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
        e.Handled = true;
    }
}
