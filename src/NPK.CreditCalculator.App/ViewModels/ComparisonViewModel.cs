using System.Collections.ObjectModel;
using System.Windows.Input;
using NPK.CreditCalculator.Core;
using NPK.CreditCalculator.Data;

namespace NPK.CreditCalculator.App.ViewModels;

public sealed class TypeFilterOption
{
    public string Display { get; init; } = string.Empty;
    public ProgramType? Type { get; init; }
}

public sealed class ComparisonRow
{
    public ComparisonRow(ComparedProgram source)
    {
        Source = source;
    }

    public ComparedProgram Source { get; }
    public CreditProgram Program => Source.Program;
    public CalculationResult Result => Source.Result;
    public int Rank => Source.Rank;

    public string RankLabel => Rank == 1 ? "№1  ★" : $"№{Rank}";
    public string BankName => Program.BankName;
    public string ProgramName => Program.Name;
    public string TypeDisplay => Program.TypeDisplay;
    public string RateText => Program.RateDisplay;
    public string PaymentText => UiFormat.MoneyRange(Result.FirstPaymentMin, Result.FirstPaymentMax);
    public string OverpayText => UiFormat.MoneyRange(Result.OverpaymentMin, Result.OverpaymentMax);
    public string TotalCostText => UiFormat.MoneyRange(Result.TotalCostMin, Result.TotalCostMax);
    public string CommissionText => Result.CommissionAmount > 0 ? UiFormat.Money(Result.CommissionAmount) : "—";
    public string PaymentNote => Result.IsDifferentiated ? "первый платёж" : "в месяц";
    public bool IsBest => Rank == 1;

    public double SortRank => Rank;
    public double SortRate => (double)Program.RateMin;
    public double SortPayment => (double)Result.FirstPaymentMin;
    public double SortOverpay => (double)Result.OverpaymentMin;
    public double SortTotalCost => (double)Result.TotalCostMin;
}

public sealed class ComparisonViewModel : ObservableObject
{
    private readonly ProgramRepository _programs;
    private readonly CalculationRepository _calculations;
    private readonly User _user;

    private decimal _lastAmount = 500_000m;
    private int _lastMonths = 36;
    private bool _calculated;

    public ComparisonViewModel(ProgramRepository programs, CalculationRepository calculations, User user)
    {
        _programs = programs;
        _calculations = calculations;
        _user = user;

        PaymentTypes = new[] { "Аннуитетный", "Дифференцированный" };
        TypeFilters = new[]
        {
            new TypeFilterOption { Display = "Все виды кредита", Type = null },
            new TypeFilterOption { Display = "Потребительский кредит", Type = ProgramType.Consumer },
            new TypeFilterOption { Display = "Автокредит", Type = ProgramType.Auto },
            new TypeFilterOption { Display = "Ипотека", Type = ProgramType.Mortgage },
            new TypeFilterOption { Display = "Рефинансирование", Type = ProgramType.Refinance }
        };
        _selectedTypeFilter = TypeFilters[0];

        CalculateCommand = new RelayCommand(Calculate);
        OpenInCalculatorCommand = new RelayCommand(OpenInCalculator, () => SelectedRow is not null);
        SaveSelectedCommand = new RelayCommand(SaveSelected, () => SelectedRow is not null);
        ResetCommand = new RelayCommand(Reset);
    }

    public IReadOnlyList<string> PaymentTypes { get; }
    public IReadOnlyList<TypeFilterOption> TypeFilters { get; }
    public ObservableCollection<ComparisonRow> Rows { get; } = new();

    public event Action<CreditProgram, decimal, int, PaymentType>? OpenInCalculatorRequested;

    private string _amountText = "500 000";
    public string AmountText { get => _amountText; set => SetProperty(ref _amountText, value); }

    private string _termText = "36";
    public string TermText { get => _termText; set => SetProperty(ref _termText, value); }

    private int _paymentTypeSelectedIndex;
    public int PaymentTypeSelectedIndex { get => _paymentTypeSelectedIndex; set => SetProperty(ref _paymentTypeSelectedIndex, value); }

    private TypeFilterOption _selectedTypeFilter;
    public TypeFilterOption SelectedTypeFilter { get => _selectedTypeFilter; set => SetProperty(ref _selectedTypeFilter, value); }

    private ComparisonRow? _selectedRow;
    public ComparisonRow? SelectedRow
    {
        get => _selectedRow;
        set
        {
            if (!SetProperty(ref _selectedRow, value)) return;
            OpenInCalculatorCommand.RaiseCanExecuteChanged();
            SaveSelectedCommand.RaiseCanExecuteChanged();
        }
    }

    private bool _hasRows;
    public bool HasRows
    {
        get => _hasRows;
        private set { if (SetProperty(ref _hasRows, value)) OnPropertyChanged(nameof(ShowEmpty)); }
    }
    public bool ShowEmpty => !HasRows;

    private string _emptyMessage = "Укажите сумму и срок кредита, затем нажмите «Подобрать предложения».";
    public string EmptyMessage { get => _emptyMessage; private set => SetProperty(ref _emptyMessage, value); }

    private string _statusText = string.Empty;
    public string StatusText { get => _statusText; private set => SetProperty(ref _statusText, value); }

    private string _bestTitle = string.Empty;
    public string BestTitle { get => _bestTitle; private set => SetProperty(ref _bestTitle, value); }

    private string _bestSubtitle = string.Empty;
    public string BestSubtitle { get => _bestSubtitle; private set => SetProperty(ref _bestSubtitle, value); }

    private string _bestRate = string.Empty;
    public string BestRate { get => _bestRate; private set => SetProperty(ref _bestRate, value); }

    private string _bestTotalCost = string.Empty;
    public string BestTotalCost { get => _bestTotalCost; private set => SetProperty(ref _bestTotalCost, value); }

    private string _savingsText = string.Empty;
    public string SavingsText { get => _savingsText; private set => SetProperty(ref _savingsText, value); }

    public ICommand CalculateCommand { get; }
    public RelayCommand OpenInCalculatorCommand { get; }
    public RelayCommand SaveSelectedCommand { get; }
    public ICommand ResetCommand { get; }

    public void Calculate()
    {
        try
        {
            if (!InputValidator.TryParseMoney(AmountText, out var amount))
                throw new ValidationException("Введите корректную сумму кредита, например 500 000.");
            if (!InputValidator.TryParseInt(TermText, out var months))
                throw new ValidationException("Введите срок кредита целым числом месяцев, например 36.");
            InputValidator.ValidateCalculationInputs(amount, months, 0m, 0m, 0m);

            var paymentType = PaymentTypeSelectedIndex == 1 ? PaymentType.Differentiated : PaymentType.Annuity;
            var programs = _programs.GetAll(includeArchived: false)
                .Where(p => p.IsActive)
                .Where(p => SelectedTypeFilter.Type is null || p.Type == SelectedTypeFilter.Type)
                .ToList();

            var compared = ProgramCatalog.Compare(programs, amount, months, paymentType);
            Rows.Clear();
            foreach (var row in compared)
                Rows.Add(new ComparisonRow(row));

            _lastAmount = amount;
            _lastMonths = months;
            _calculated = true;

            if (Rows.Count == 0)
            {
                HasRows = false;
                SelectedRow = null;
                EmptyMessage = $"Для суммы {UiFormat.Money(amount)} и срока {months} мес. подходящих предложений не найдено. Измените параметры или выберите другой вид кредита.";
                StatusText = "Подходящих предложений не найдено.";
                ClearBest();
                return;
            }

            HasRows = true;
            SelectedRow = Rows[0];
            var best = Rows[0];
            BestTitle = $"{best.BankName} — {best.ProgramName}";
            BestSubtitle = $"{best.RateText} годовых · {best.PaymentNote}: {UiFormat.Money(best.Result.FirstPaymentMin)} · {paymentType.ToRussian().ToLowerInvariant()} платёж";
            BestRate = best.RateText;
            BestTotalCost = UiFormat.MoneyRange(best.Result.TotalCostMin, best.Result.TotalCostMax);

            var worst = Rows[^1];
            var savings = worst.Result.TotalCostMin - best.Result.TotalCostMin;
            SavingsText = savings > 0 ? $"Экономия до {UiFormat.Money(savings)} по сравнению с последним предложением в выборке." : "Предложения сопоставимы по стоимости.";
            StatusText = $"Подобрано предложений: {Rows.Count} · {UiFormat.Money(amount)}, {months} мес., {paymentType.ToRussian().ToLowerInvariant()} платёж.";
        }
        catch (ValidationException ex)
        {
            Rows.Clear();
            SelectedRow = null;
            HasRows = false;
            _calculated = false;
            EmptyMessage = ex.Message;
            StatusText = "Проверьте параметры подбора.";
            ClearBest();
        }
    }

    public void Reset()
    {
        AmountText = "500 000";
        TermText = "36";
        PaymentTypeSelectedIndex = 0;
        SelectedTypeFilter = TypeFilters[0];
        Calculate();
    }

    private void OpenInCalculator()
    {
        if (SelectedRow is null || !_calculated) return;
        OpenInCalculatorRequested?.Invoke(SelectedRow.Program, _lastAmount, _lastMonths, SelectedRow.Result.PaymentType);
    }

    private void SaveSelected()
    {
        if (SelectedRow is null || !_calculated) return;

        try
        {
            var row = SelectedRow;
            var title = $"{row.Program.Name} — {UiFormat.Money(_lastAmount)} на {_lastMonths} мес.";
            var calculation = CalculationFactory.Create(
                _user.Id,
                _user.FullName,
                row.Program,
                title,
                _lastAmount,
                _lastMonths,
                row.Result.PaymentType,
                row.Program.RateMin,
                row.Program.RateMax,
                row.Program.CommissionPercent,
                row.Result);

            _calculations.Add(calculation);
            StatusText = $"Предложение «{row.BankName} — {row.ProgramName}» сохранено в историю (№{calculation.Id}).";
        }
        catch (Exception ex)
        {
            StatusText = "Не удалось сохранить предложение: " + ex.Message;
        }
    }

    private void ClearBest()
    {
        BestTitle = string.Empty;
        BestSubtitle = string.Empty;
        BestRate = string.Empty;
        BestTotalCost = string.Empty;
        SavingsText = string.Empty;
    }
}
