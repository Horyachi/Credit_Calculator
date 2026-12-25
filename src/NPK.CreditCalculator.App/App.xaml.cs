using System.IO;
using System.Windows;
using System.Windows.Threading;
using NPK.CreditCalculator.App.Demo;
using NPK.CreditCalculator.App.Views;
using NPK.CreditCalculator.Data;

namespace NPK.CreditCalculator.App;

public partial class App : Application
{
    public bool IsDemoMode { get; private set; }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        string? demoDir = null;
        string? dbPath = null;
        for (var i = 0; i < e.Args.Length; i++)
        {
            if (e.Args[i] == "--demo" && i + 1 < e.Args.Length)
                demoDir = e.Args[++i];
            else if (e.Args[i] == "--db" && i + 1 < e.Args.Length)
                dbPath = e.Args[++i];
        }

        IsDemoMode = !string.IsNullOrWhiteSpace(demoDir);
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        try
        {
            if (IsDemoMode)
            {
                await DemoRunner.RunAsync(Path.GetFullPath(demoDir!));
                Shutdown(0);
                return;
            }

            dbPath ??= Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "NPK", "CreditCalculator", "credit_calculator.db");

            var db = new DatabaseContext(dbPath);
            new DatabaseInitializer(db).Initialize(seedDemoData: true);
            RunLoginLoop(db);
        }
        catch (Exception ex)
        {
            if (IsDemoMode)
            {
                try
                {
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
                    "Не удалось запустить приложение:\n" + ex.Message +
                    "\n\nПроверьте права на запись в папку данных пользователя.",
                    "Ошибка запуска",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            Shutdown(1);
        }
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
                var dir = Path.Combine(Path.GetTempPath(), "npk-demo-crash");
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
            "\n\nЕсли ошибка повторяется, перезапустите приложение. Данные расчётов сохраняются в локальной базе SQLite.",
            "Ошибка",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
        e.Handled = true;
    }
}
