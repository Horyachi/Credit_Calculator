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

public sealed class CatalogViewModel : ObservableObject
{
    private readonly ProgramRepository _programs;
    private readonly User _user;
    private List<CreditProgram> _all = new();

    public CatalogViewModel(ProgramRepository programs, User user)
    {
        _programs = programs;
        _user = user;
        CanManage = AccessControl.CanManagePrograms(user.Role);

        TypeFilters = new[]
        {
            new TypeFilterOption { Display = "Все виды кредита", Type = null },
            new TypeFilterOption { Display = "Потребительский кредит", Type = ProgramType.Consumer },
            new TypeFilterOption { Display = "Автокредит", Type = ProgramType.Auto },
            new TypeFilterOption { Display = "Ипотека", Type = ProgramType.Mortgage },
            new TypeFilterOption { Display = "Рефинансирование", Type = ProgramType.Refinance }
        };
        _selectedTypeFilter = TypeFilters[0];

        RefreshCommand = new RelayCommand(Refresh);
        AddCommand = new RelayCommand(Add, () => CanManage);
        EditCommand = new RelayCommand(Edit, () => CanManage && SelectedProgram is not null);
        DeleteCommand = new RelayCommand(Delete, () => CanManage && SelectedProgram is not null);
        ImportCommand = new RelayCommand(Import, () => CanManage);
        ExportCommand = new RelayCommand(Export);

        Refresh();
    }

    public bool CanManage { get; }
    public string AccessHint => CanManage
        ? "Роль позволяет добавлять, изменять и удалять кредитные программы, а также импортировать и экспортировать каталог."
        : "Режим просмотра: роль «Клиент» не позволяет изменять каталог кредитных предложений.";

    public IReadOnlyList<TypeFilterOption> TypeFilters { get; }
    public ObservableCollection<CreditProgram> Programs { get; } = new();

    private TypeFilterOption _selectedTypeFilter;
    public TypeFilterOption SelectedTypeFilter { get => _selectedTypeFilter; set { if (SetProperty(ref _selectedTypeFilter, value)) ApplyFilter(); } }

    private string _searchText = string.Empty;
    public string SearchText { get => _searchText; set { if (SetProperty(ref _searchText, value)) ApplyFilter(); } }

    private bool _showArchived;
    public bool ShowArchived { get => _showArchived; set { if (SetProperty(ref _showArchived, value)) ApplyFilter(); } }

    private CreditProgram? _selectedProgram;
    public CreditProgram? SelectedProgram
    {
        get => _selectedProgram;
        set
        {
            if (!SetProperty(ref _selectedProgram, value)) return;
            EditCommand.RaiseCanExecuteChanged();
            DeleteCommand.RaiseCanExecuteChanged();
        }
    }

    private string _countText = string.Empty;
    public string CountText { get => _countText; private set => SetProperty(ref _countText, value); }

    private bool _isEmpty;
    public bool IsEmpty { get => _isEmpty; private set => SetProperty(ref _isEmpty, value); }

    private string _statusMessage = string.Empty;
    public string StatusMessage { get => _statusMessage; private set { if (SetProperty(ref _statusMessage, value)) OnPropertyChanged(nameof(HasStatus)); } }
    public bool HasStatus => !string.IsNullOrWhiteSpace(StatusMessage);

    private bool _statusIsError;
    public bool StatusIsError { get => _statusIsError; private set => SetProperty(ref _statusIsError, value); }

    public ICommand RefreshCommand { get; }
    public RelayCommand AddCommand { get; }
    public RelayCommand EditCommand { get; }
    public RelayCommand DeleteCommand { get; }
    public RelayCommand ImportCommand { get; }
    public RelayCommand ExportCommand { get; }

    public void Refresh()
    {
        var selectedId = SelectedProgram?.Id;
        _all = _programs.GetAll(includeArchived: true);
        ApplyFilter(selectedId);
    }

    private void ApplyFilter(int? selectId = null)
    {
        selectId ??= SelectedProgram?.Id;
        var filtered = ProgramCatalog.Filter(_all, SearchText, SelectedTypeFilter?.Type, onlyActive: !ShowArchived);
        Programs.Clear();
        foreach (var program in filtered)
            Programs.Add(program);
        SelectedProgram = selectId.HasValue ? Programs.FirstOrDefault(p => p.Id == selectId.Value) : null;
        CountText = $"Показано: {Programs.Count} из {_all.Count}";
        IsEmpty = Programs.Count == 0;
        EditCommand.RaiseCanExecuteChanged();
        DeleteCommand.RaiseCanExecuteChanged();
    }

    private void Add()
    {
        var editor = new ProgramEditorWindow(null, _programs) { Owner = Application.Current?.MainWindow };
        if (editor.ShowDialog() == true)
        {
            Refresh();
            SetStatus($"Программа «{editor.SavedProgram?.Name}» добавлена в каталог.", isError: false);
        }
    }

    private void Edit()
    {
        if (SelectedProgram is null) return;
        var editor = new ProgramEditorWindow(SelectedProgram, _programs) { Owner = Application.Current?.MainWindow };
        if (editor.ShowDialog() == true)
        {
            Refresh();
            SetStatus($"Программа «{editor.SavedProgram?.Name}» обновлена.", isError: false);
        }
    }

    private void Delete()
    {
        if (SelectedProgram is null) return;
        var answer = MessageBox.Show(
            $"Удалить программу «{SelectedProgram.BankName} — {SelectedProgram.Name}»?\n\nСохранённые расчёты останутся в истории, но потеряют связь с программой.",
            "Удаление программы",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;

        try
        {
            var name = SelectedProgram.Name;
            _programs.Delete(SelectedProgram.Id);
            SelectedProgram = null;
            Refresh();
            SetStatus($"Программа «{name}» удалена из каталога.", isError: false);
        }
        catch (Exception ex)
        {
            SetStatus("Не удалось удалить программу: " + ex.Message, isError: true);
        }
    }

    private void Import()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Импорт кредитных программ из JSON",
            Filter = "JSON-файлы (*.json)|*.json|Все файлы (*.*)|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            var info = new FileInfo(dialog.FileName);
            if (info.Length > 5 * 1024 * 1024)
                throw new ValidationException("Размер файла импорта не должен превышать 5 МБ.");

            var result = _programs.ImportFromJson(File.ReadAllText(dialog.FileName, Encoding.UTF8));
            Refresh();
            if (result.Errors.Count > 0)
            {
                var message = $"Добавлено: {result.Added}, обновлено: {result.Updated}.\nОшибки ({result.Errors.Count}):\n" +
                              string.Join("\n", result.Errors.Take(8));
                if (result.Errors.Count > 8) message += "\n…";
                MessageBox.Show(message, "Импорт завершён с замечаниями", MessageBoxButton.OK, MessageBoxImage.Warning);
                SetStatus($"Импорт завершён: добавлено {result.Added}, обновлено {result.Updated}, ошибок {result.Errors.Count}.", isError: result.Total == 0);
            }
            else
            {
                MessageBox.Show($"Добавлено: {result.Added}, обновлено: {result.Updated}.", "Импорт завершён", MessageBoxButton.OK, MessageBoxImage.Information);
                SetStatus($"Импорт завершён: добавлено {result.Added}, обновлено {result.Updated}.", isError: false);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ValidationException)
        {
            MessageBox.Show("Не удалось выполнить импорт:\n" + ex.Message, "Ошибка импорта", MessageBoxButton.OK, MessageBoxImage.Error);
            SetStatus("Ошибка импорта: " + ex.Message, isError: true);
        }
    }

    private void Export()
    {
        var dialog = new SaveFileDialog
        {
            Title = "Экспорт каталога кредитных программ",
            Filter = "JSON-файлы (*.json)|*.json",
            FileName = "credit_programs.json",
            AddExtension = true,
            DefaultExt = ".json"
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            File.WriteAllText(dialog.FileName, _programs.ExportToJson(), new UTF8Encoding(false));
            SetStatus($"Каталог экспортирован: {Path.GetFileName(dialog.FileName)}.", isError: false);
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
