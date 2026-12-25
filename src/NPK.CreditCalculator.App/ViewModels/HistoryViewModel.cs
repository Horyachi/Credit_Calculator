using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using NPK.CreditCalculator.App.Dialogs;
using NPK.CreditCalculator.Core;
using NPK.CreditCalculator.Data;

namespace NPK.CreditCalculator.App.ViewModels;

public sealed class HistoryViewModel : ObservableObject
{
    private readonly CalculationRepository _calculations;
    private readonly User _user;
    private List<Calculation> _all = new();

    public HistoryViewModel(CalculationRepository calculations, User user)
    {
        _calculations = calculations;
        _user = user;

        RefreshCommand = new RelayCommand(Refresh);
        OpenCommand = new RelayCommand(Open, () => SelectedCalculation is not null);
        DeleteCommand = new RelayCommand(Delete, () => CanDeleteSelected);
        ExportCommand = new RelayCommand(Export, () => SelectedCalculation is not null || Items.Count > 0);

        Refresh();
    }

    public ObservableCollection<Calculation> Items { get; } = new();

    private Calculation? _selectedCalculation;
    public Calculation? SelectedCalculation
    {
        get => _selectedCalculation;
        set
        {
            if (!SetProperty(ref _selectedCalculation, value)) return;
            OnPropertyChanged(nameof(CanDeleteSelected));
            OpenCommand.RaiseCanExecuteChanged();
            DeleteCommand.RaiseCanExecuteChanged();
        }
    }

    public bool CanDeleteSelected => SelectedCalculation is not null &&
        (SelectedCalculation.UserId == _user.Id || AccessControl.CanDeleteOtherCalculations(_user.Role));

    private string _searchText = string.Empty;
    public string SearchText { get => _searchText; set { if (SetProperty(ref _searchText, value)) ApplyFilter(); } }

    private string _countText = string.Empty;
    public string CountText { get => _countText; private set => SetProperty(ref _countText, value); }

    private string _scopeText = string.Empty;
    public string ScopeText { get => _scopeText; private set => SetProperty(ref _scopeText, value); }

    private bool _isEmpty;
    public bool IsEmpty { get => _isEmpty; private set => SetProperty(ref _isEmpty, value); }

    private string _emptyMessage = "История расчётов пока пуста. Создайте расчёт в калькуляторе или сохраните предложение из подбора.";
    public string EmptyMessage { get => _emptyMessage; private set => SetProperty(ref _emptyMessage, value); }

    private string _statusMessage = string.Empty;
    public string StatusMessage { get => _statusMessage; private set { if (SetProperty(ref _statusMessage, value)) OnPropertyChanged(nameof(HasStatus)); } }
    public bool HasStatus => !string.IsNullOrWhiteSpace(StatusMessage);

    private bool _statusIsError;
    public bool StatusIsError { get => _statusIsError; private set => SetProperty(ref _statusIsError, value); }

    public ICommand RefreshCommand { get; }
    public RelayCommand OpenCommand { get; }
    public RelayCommand DeleteCommand { get; }
    public RelayCommand ExportCommand { get; }

    public void Refresh()
    {
        var selectedId = SelectedCalculation?.Id;
        _all = _calculations.GetAll(AccessControl.CanViewAllCalculations(_user.Role) ? null : _user.Id);
        ScopeText = AccessControl.CanViewAllCalculations(_user.Role)
            ? "Отображаются расчёты всех пользователей системы"
            : "Отображаются только ваши сохранённые расчёты";
        ApplyFilter(selectedId);
        ExportCommand.RaiseCanExecuteChanged();
    }

    private void ApplyFilter(int? selectedId = null)
    {
        var term = (SearchText ?? string.Empty).Trim();
        var filtered = string.IsNullOrEmpty(term)
            ? _all
            : _all.Where(c =>
                c.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                c.BankName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                c.ProgramName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                c.UserName.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();

        Items.Clear();
        foreach (var item in filtered)
            Items.Add(item);

        SelectedCalculation = selectedId.HasValue ? Items.FirstOrDefault(i => i.Id == selectedId.Value) : Items.FirstOrDefault();
        CountText = $"Расчётов: {Items.Count}" + (Items.Count != _all.Count ? $" из {_all.Count}" : string.Empty);
        IsEmpty = Items.Count == 0;
        EmptyMessage = _all.Count == 0
            ? "История расчётов пока пуста. Создайте расчёт в калькуляторе или сохраните предложение из подбора."
            : "По запросу ничего не найдено. Измените поисковую строку или очистите поле поиска.";
        ExportCommand.RaiseCanExecuteChanged();
    }

    private void Open()
    {
        if (SelectedCalculation is null) return;
        var full = _calculations.GetById(SelectedCalculation.Id) ?? SelectedCalculation;
        var details = new CalculationDetailsWindow(full) { Owner = Application.Current?.MainWindow };
        details.ShowDialog();
        Refresh();
    }

    private void Delete()
    {
        if (SelectedCalculation is null) return;
        if (!CanDeleteSelected)
        {
            SetStatus("Недостаточно прав: удалить можно только собственный расчёт.", isError: true);
            return;
        }

        var answer = MessageBox.Show(
            $"Удалить расчёт №{SelectedCalculation.Id} «{SelectedCalculation.Title}»?\n\nДействие нельзя отменить.",
            "Удаление расчёта",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;

        try
        {
            var id = SelectedCalculation.Id;
            _calculations.Delete(id);
            SelectedCalculation = null;
            Refresh();
            SetStatus($"Расчёт №{id} удалён.", isError: false);
        }
        catch (Exception ex)
        {
            SetStatus("Не удалось удалить расчёт: " + ex.Message, isError: true);
        }
    }

    private void Export()
    {
        if (Items.Count == 0) return;
        var dialog = new SaveFileDialog
        {
            Title = "Экспорт истории расчётов",
            Filter = "CSV-файлы (*.csv)|*.csv",
            FileName = "calculations_history.csv",
            AddExtension = true,
            DefaultExt = ".csv"
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            File.WriteAllText(dialog.FileName, ReportExporter.CalculationsToCsv(Items), new UTF8Encoding(true));
            SetStatus($"История экспортирована: {Path.GetFileName(dialog.FileName)} ({Items.Count} записей).", isError: false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetStatus("Ошибка экспорта: " + ex.Message, isError: true);
        }
    }

    private void SetStatus(string message, bool isError)
    {
        StatusMessage = message;
        StatusIsError = isError;
    }
}
