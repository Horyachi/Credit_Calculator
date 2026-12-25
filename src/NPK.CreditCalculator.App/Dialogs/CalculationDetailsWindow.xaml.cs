using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using Microsoft.Win32;
using NPK.CreditCalculator.Core;

namespace NPK.CreditCalculator.App.Dialogs;

public partial class CalculationDetailsWindow : Window
{
    private readonly Calculation _calculation;

    public FrameworkElement CaptureRoot => RootGrid;

    public CalculationDetailsWindow(Calculation calculation)
    {
        InitializeComponent();
        _calculation = calculation;
        DataContext = calculation;
        Title = $"Расчёт №{calculation.Id} — NPK Credit Calculator";
    }

    private void ExportCsv_Click(object sender, RoutedEventArgs e)
    {
        if (_calculation.Schedule.Count == 0)
        {
            MessageBox.Show("Для этого расчёта график платежей отсутствует.", "Экспорт", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "Экспорт графика платежей",
            Filter = "CSV-файлы (*.csv)|*.csv",
            FileName = $"schedule_{_calculation.Id}.csv",
            AddExtension = true,
            DefaultExt = ".csv"
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            File.WriteAllText(dialog.FileName, ReportExporter.ScheduleToCsv(_calculation.Schedule), new UTF8Encoding(true));
            MessageBox.Show("График платежей экспортирован:\n" + dialog.FileName, "Экспорт завершён", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show("Не удалось сохранить файл:\n" + ex.Message, "Ошибка экспорта", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OpenHtml_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Сохранение печатной формы",
            Filter = "HTML-файл (*.html)|*.html",
            FileName = $"credit_report_{_calculation.Id}.html",
            AddExtension = true,
            DefaultExt = ".html"
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            File.WriteAllText(dialog.FileName, ReportExporter.BuildHtmlReport(_calculation), new UTF8Encoding(false));
            Process.Start(new ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось сформировать печатную форму:\n" + ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
