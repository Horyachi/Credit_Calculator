using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NPK.CreditCalculator.App.Dialogs;
using NPK.CreditCalculator.App.ViewModels;
using NPK.CreditCalculator.App.Views;
using NPK.CreditCalculator.Core;
using NPK.CreditCalculator.Data;

namespace NPK.CreditCalculator.App.Demo;

/// <summary>Автоматический прогон сценариев и сохранение иллюстраций для пояснительной записки.</summary>
public static class DemoRunner
{
    public static async Task RunAsync(string outputDir)
    {
        Directory.CreateDirectory(outputDir);
        var dbPath = Path.Combine(outputDir, "demo.db");
        DeleteDatabaseFiles(dbPath);

        var db = new DatabaseContext(dbPath);
        new DatabaseInitializer(db).Initialize(seedDemoData: true);

        var users = new UserRepository(db);
        var programs = new ProgramRepository(db);
        var calculations = new CalculationRepository(db);

        var admin = users.Authenticate("admin", "admin123").User!;
        var manager = users.Authenticate("manager", "manager123").User!;
        var client = users.Authenticate("client", "client123").User!;

        // Демонстрационная история расчётов
        SaveSample(calculations, programs, client, "Сбербанк", "Наличными", 500_000m, 36, PaymentType.Annuity, "Семейный бюджет", 3);
        SaveSample(calculations, programs, client, "Альфа-Банк", "Без справок", 250_000m, 24, PaymentType.Differentiated, "Ремонт квартиры", 1);
        SaveSample(calculations, programs, manager, "ВТБ", "Универсальный", 700_000m, 48, PaymentType.Annuity, "Покупка автомобиля", 2);
        SaveSample(calculations, programs, admin, "ГПБ", "Прайм", 400_000m, 24, PaymentType.Annuity, "Подушка безопасности", 5);
        SaveSample(calculations, programs, client, "Сбербанк", "С комиссией", 600_000m, 36, PaymentType.Annuity, "Кредит с комиссией", 4);

        // 1. Окно входа
        var login = new LoginWindow(db);
        login.Show();
        login.FillDemo("client", "client123");
        await Task.Delay(350);
        Capture(login.CaptureRoot, Path.Combine(outputDir, "01_login.png"));
        login.Close();

        // 2. Основное окно
        var main = new MainWindow(admin, db);
        main.Show();
        await Task.Delay(600);
        var vm = main.ViewModel;

        vm.Navigate("dashboard");
        await Task.Delay(350);
        Capture(main.CaptureRoot, Path.Combine(outputDir, "02_dashboard.png"));

        // 3. Калькулятор: сводка, график, сохранение
        vm.Navigate("calculator");
        await Task.Delay(200);
        var sber = programs.GetAll().First(p => p.BankName.Contains("Сбербанк") && p.Name.Contains("Наличными"));
        vm.Calculator.LoadFromProgram(sber, 500_000m, 36, PaymentType.Annuity);
        await Task.Delay(450);
        Capture(main.CaptureRoot, Path.Combine(outputDir, "03_calculator.png"));

        vm.Calculator.SelectedTabIndex = 1;
        await Task.Delay(350);
        Capture(main.CaptureRoot, Path.Combine(outputDir, "04_schedule.png"));
        vm.Calculator.SelectedTabIndex = 0;
        await Task.Delay(150);
        vm.Calculator.SaveCommand.Execute(null);
        await Task.Delay(200);

        // 4. Подбор предложений
        vm.Navigate("comparison");
        vm.Comparison.ResetCommand.Execute(null);
        await Task.Delay(500);
        Capture(main.CaptureRoot, Path.Combine(outputDir, "05_comparison.png"));

        // 5. Каталог программ
        vm.Navigate("catalog");
        await Task.Delay(400);
        Capture(main.CaptureRoot, Path.Combine(outputDir, "06_catalog.png"));

        // 6. Диалог редактирования программы
        var editor = new ProgramEditorWindow(null, programs) { Owner = main };
        editor.Show();
        await Task.Delay(400);
        Capture(editor.CaptureRoot, Path.Combine(outputDir, "07_program_editor.png"));
        editor.Close();

        // 7. История и карточка расчёта
        vm.Navigate("history");
        await Task.Delay(350);
        vm.History.SelectedCalculation = vm.History.Items.FirstOrDefault();
        await Task.Delay(250);
        Capture(main.CaptureRoot, Path.Combine(outputDir, "08_history.png"));

        if (vm.History.SelectedCalculation is not null)
        {
            var full = calculations.GetById(vm.History.SelectedCalculation.Id) ?? vm.History.SelectedCalculation;
            var details = new CalculationDetailsWindow(full) { Owner = main };
            details.Show();
            await Task.Delay(400);
            Capture(details.CaptureRoot, Path.Combine(outputDir, "09_details.png"));
            details.Close();
        }

        // 8. Аналитика
        vm.Navigate("analytics");
        await Task.Delay(500);
        Capture(main.CaptureRoot, Path.Combine(outputDir, "10_analytics.png"));

        // 9. Пользователи
        vm.Navigate("users");
        await Task.Delay(400);
        Capture(main.CaptureRoot, Path.Combine(outputDir, "11_users.png"));

        main.Close();
        await Task.Delay(250);
        DeleteDatabaseFiles(dbPath);
    }

    private static void SaveSample(
        CalculationRepository calculations,
        ProgramRepository programs,
        User user,
        string bankFragment,
        string programFragment,
        decimal amount,
        int months,
        PaymentType paymentType,
        string title,
        int daysAgo)
    {
        var program = programs.GetAll().First(p =>
            p.BankName.Contains(bankFragment, StringComparison.OrdinalIgnoreCase) &&
            p.Name.Contains(programFragment, StringComparison.OrdinalIgnoreCase));

        var result = FinancialCalculator.Calculate(
            amount,
            months,
            program.RateMin,
            program.RateMax,
            paymentType,
            program.CommissionPercent,
            buildSchedules: true);

        var calculation = CalculationFactory.Create(
            user.Id,
            user.FullName,
            program,
            title,
            amount,
            months,
            paymentType,
            program.RateMin,
            program.RateMax,
            program.CommissionPercent,
            result,
            "Демонстрационный расчёт для иллюстрации работы системы",
            DateTime.Now.AddDays(-daysAgo).AddHours(-1));

        calculations.Add(calculation);
    }

    private static void Capture(FrameworkElement element, string path)
    {
        element.UpdateLayout();
        const double scale = 1.5;
        var totalWidth = element.ActualWidth + element.Margin.Left + element.Margin.Right;
        var totalHeight = element.ActualHeight + element.Margin.Top + element.Margin.Bottom;
        var width = Math.Max(1, (int)Math.Ceiling(totalWidth * scale));
        var height = Math.Max(1, (int)Math.Ceiling(totalHeight * scale));
        var bitmap = new RenderTargetBitmap(width, height, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(element);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static void DeleteDatabaseFiles(string dbPath)
    {
        foreach (var suffix in new[] { string.Empty, "-wal", "-shm", "-journal" })
        {
            var path = dbPath + suffix;
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch
            {
                // Файл может быть занят — при повторном запуске он будет перезаписан.
            }
        }
    }
}
