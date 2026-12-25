using System.Collections.ObjectModel;
using System.Windows.Input;
using NPK.CreditCalculator.Core;
using NPK.CreditCalculator.Data;

namespace NPK.CreditCalculator.App.ViewModels;

public sealed class ProgramOption
{
    public CreditProgram? Program { get; init; }
    public string Display { get; init; } = string.Empty;
}

public sealed class CalculatorViewModel : ObservableObject
{
    private readonly ProgramRepository _programs;
    private readonly CalculationRepository _calculations;
    private readonly User _user;

    private bool _suppressInvalidation;
    private CalculationResult? _lastResult;
    private CreditProgram? _lastProgram;
    private decimal _lastAmount;
    private int _lastMonths;
    private decimal _lastRateMin;
    private decimal _lastRateMax;
    private decimal _lastCommissionPercent;

    public CalculatorViewModel(ProgramRepository programs, CalculationRepository calculations, User user)
    {
        _programs = programs;
        _calculations = calculations;
        _user = user;

        PaymentTypes = new[] { "Аннуитетный", "Дифференцированный" };
        CalculateCommand = new RelayCommand(Calculate);
        SaveCommand = new RelayCommand(Save, () => CanSave);
        ResetCommand = new RelayCommand(Reset);

        _suppressInvalidation = true;
        AmountText = "500 000";
        TermText = "36";
        RateMinText = "19,9";
        RateMaxText = "19,9";
        CommissionText = "0";
        PaymentTypeSelectedIndex = 0;
        _suppressInvalidation = false;
        LoadPrograms(null, selectFirst: true);
    }

    public ObservableCollection<ProgramOption> Programs { get; } = new();
    public IReadOnlyList<string> PaymentTypes { get; }
    public ObservableCollection<ScheduleRow> Schedule { get; } = new();

    private ProgramOption? _selectedProgram;
    public ProgramOption? SelectedProgram
    {
        get => _selectedProgram;
        set
        {
            if (!SetProperty(ref _selectedProgram, value)) return;
            if (_suppressInvalidation) return;
            if (value?.Program is not null)
                ApplyProgramDefaults(value.Program);
            else
                InvalidateResult("Выбран ручной режим — задайте ставку и комиссию самостоятельно.");
        }
    }

    private string _amountText = string.Empty;
    public string AmountText { get => _amountText; set { if (SetProperty(ref _amountText, value)) InvalidateResult(); } }

    private string _termText = string.Empty;
    public string TermText { get => _termText; set { if (SetProperty(ref _termText, value)) InvalidateResult(); } }

    private string _rateMinText = string.Empty;
    public string RateMinText { get => _rateMinText; set { if (SetProperty(ref _rateMinText, value)) InvalidateResult(); } }

    private string _rateMaxText = string.Empty;
    public string RateMaxText { get => _rateMaxText; set { if (SetProperty(ref _rateMaxText, value)) InvalidateResult(); } }

    private string _commissionText = string.Empty;
    public string CommissionText { get => _commissionText; set { if (SetProperty(ref _commissionText, value)) InvalidateResult(); } }

    private int _paymentTypeSelectedIndex;
    public int PaymentTypeSelectedIndex
    {
        get => _paymentTypeSelectedIndex;
        set { if (SetProperty(ref _paymentTypeSelectedIndex, value)) InvalidateResult(); }
    }

    private int _selectedTabIndex;
    public int SelectedTabIndex { get => _selectedTabIndex; set => SetProperty(ref _selectedTabIndex, value); }

    private bool _hasResult;
    public bool HasResult { get => _hasResult; private set { if (SetProperty(ref _hasResult, value)) OnPropertyChanged(nameof(HasNoResult)); } }
    public bool HasNoResult => !HasResult;

    private bool _canSave;
    public bool CanSave
    {
        get => _canSave;
        private set { if (SetProperty(ref _canSave, value)) SaveCommand.RaiseCanExecuteChanged(); }
    }

    private string _statusMessage = "Задайте параметры и нажмите «Рассчитать».";
    public string StatusMessage { get => _statusMessage; private set { if (SetProperty(ref _statusMessage, value)) OnPropertyChanged(nameof(HasStatus)); } }
    public bool HasStatus => !string.IsNullOrWhiteSpace(StatusMessage);

    private bool _statusIsError;
    public bool StatusIsError { get => _statusIsError; private set => SetProperty(ref _statusIsError, value); }

    private string _paymentTitle = "Ежемесячный платёж";
    public string PaymentTitle { get => _paymentTitle; private set => SetProperty(ref _paymentTitle, value); }

    private string _paymentValue = "—";
    public string PaymentValue { get => _paymentValue; private set => SetProperty(ref _paymentValue, value); }

    private string _paymentSubtitle = "Результат появится после расчёта";
    public string PaymentSubtitle { get => _paymentSubtitle; private set => SetProperty(ref _paymentSubtitle, value); }

    private string _totalPaidValue = "—";
    public string TotalPaidValue { get => _totalPaidValue; private set => SetProperty(ref _totalPaidValue, value); }

    private string _overpaymentValue = "—";
    public string OverpaymentValue { get => _overpaymentValue; private set => SetProperty(ref _overpaymentValue, value); }

    private string _totalCostValue = "—";
    public string TotalCostValue { get => _totalCostValue; private set => SetProperty(ref _totalCostValue, value); }

    private string _commissionSubtitle = "без комиссии";
    public string CommissionSubtitle { get => _commissionSubtitle; private set => SetProperty(ref _commissionSubtitle, value); }

    private string _resultSubtitle = string.Empty;
    public string ResultSubtitle { get => _resultSubtitle; private set => SetProperty(ref _resultSubtitle, value); }

    private string _scheduleSummary = "График платежей";
    public string ScheduleSummary { get => _scheduleSummary; private set => SetProperty(ref _scheduleSummary, value); }

    private string _legendPrincipalText = "0 ₽";
    public string LegendPrincipalText { get => _legendPrincipalText; private set => SetProperty(ref _legendPrincipalText, value); }

    private string _legendInterestText = "0 ₽";
    public string LegendInterestText { get => _legendInterestText; private set => SetProperty(ref _legendInterestText, value); }

    private string _legendCommissionText = "0 ₽";
    public string LegendCommissionText { get => _legendCommissionText; private set => SetProperty(ref _legendCommissionText, value); }

    public double ChartPrincipal => (double)_lastAmount;
    public double ChartInterest => (double)(_lastResult?.OverpaymentMin ?? 0m);
    public double ChartCommission => (double)(_lastResult?.CommissionAmount ?? 0m);

    public ICommand CalculateCommand { get; }
    public RelayCommand SaveCommand { get; }
    public ICommand ResetCommand { get; }

    public void RefreshPrograms()
    {
        var currentId = SelectedProgram?.Program?.Id;
        LoadPrograms(currentId, selectFirst: false);
    }

    public void LoadFromProgram(CreditProgram program, decimal amount, int months, PaymentType paymentType)
    {
        LoadPrograms(program.Id, selectFirst: false);
        _suppressInvalidation = true;
        RateMinText = program.RateMin.ToString("0.##", UiFormat.Ru);
        RateMaxText = program.RateMax.ToString("0.##", UiFormat.Ru);
        CommissionText = program.CommissionPercent.ToString("0.##", UiFormat.Ru);
        AmountText = amount.ToString("N0", UiFormat.Ru).Replace('\u00A0', ' ');
        TermText = months.ToString();
        PaymentTypeSelectedIndex = paymentType == PaymentType.Annuity ? 0 : 1;
        _suppressInvalidation = false;
        Calculate();
    }

    public void Calculate()
    {
        try
        {
            if (!InputValidator.TryParseMoney(AmountText, out var amount))
                throw new ValidationException("Введите корректную сумму кредита, например 500 000.");
            if (!InputValidator.TryParseInt(TermText, out var months))
                throw new ValidationException("Введите срок кредита целым числом месяцев, например 36.");
            if (!InputValidator.TryParseMoney(RateMinText, out var rateMin))
                throw new ValidationException("Введите минимальную процентную ставку, например 19,9.");
            if (!InputValidator.TryParseMoney(RateMaxText, out var rateMax))
                throw new ValidationException("Введите максимальную процентную ставку, например 24,9.");
            if (!InputValidator.TryParseMoney(CommissionText, out var commission))
                throw new ValidationException("Введите комиссию в процентах (0, если комиссии нет).");

            FinancialCalculator.ValidateParameters(amount, months, rateMin, rateMax, commission);

            var paymentType = PaymentTypeSelectedIndex == 1 ? PaymentType.Differentiated : PaymentType.Annuity;
            var result = FinancialCalculator.Calculate(amount, months, rateMin, rateMax, paymentType, commission, buildSchedules: true);

            _lastResult = result;
            _lastProgram = SelectedProgram?.Program;
            _lastAmount = amount;
            _lastMonths = months;
            _lastRateMin = rateMin;
            _lastRateMax = rateMax;
            _lastCommissionPercent = commission;

            IsDifferentiated = paymentType == PaymentType.Differentiated;
            PaymentTitle = IsDifferentiated ? "Первый платёж" : "Ежемесячный платёж";
            PaymentValue = IsDifferentiated
                ? UiFormat.MoneyRange(result.FirstPaymentMin, result.FirstPaymentMax)
                : UiFormat.MoneyRange(result.MonthlyPaymentMin, result.MonthlyPaymentMax);
            PaymentSubtitle = IsDifferentiated
                ? $"последний платёж: {UiFormat.MoneyRange(result.LastPaymentMin, result.LastPaymentMax)}"
                : $"фиксированный платёж · {UiFormat.RateRange(result.RateMin, result.RateMax)} годовых";
            TotalPaidValue = UiFormat.MoneyRange(result.TotalPaidMin, result.TotalPaidMax);
            OverpaymentValue = UiFormat.MoneyRange(result.OverpaymentMin, result.OverpaymentMax);
            TotalCostValue = UiFormat.MoneyRange(result.TotalCostMin, result.TotalCostMax);
            CommissionSubtitle = result.CommissionAmount > 0
                ? $"включая комиссию {UiFormat.Money(result.CommissionAmount)}"
                : "без единовременной комиссии";
            ResultSubtitle = $"{UiFormat.Money(amount)} · {months} мес. · {UiFormat.RateRange(rateMin, rateMax)} · {paymentType.ToRussian().ToLowerInvariant()} платёж";
            ScheduleSummary = $"График платежей по минимальной ставке · {months} мес.";

            LegendPrincipalText = UiFormat.Money(amount);
            LegendInterestText = UiFormat.MoneyRange(result.OverpaymentMin, result.OverpaymentMax);
            LegendCommissionText = UiFormat.Money(result.CommissionAmount);

            Schedule.Clear();
            foreach (var row in result.Schedule)
                Schedule.Add(row);

            HasResult = true;
            OnPropertiesChanged(nameof(ChartPrincipal), nameof(ChartInterest), nameof(ChartCommission));
            CanSave = true;
            SetStatus($"Расчёт выполнен: {UiFormat.Money(amount)} на {months} мес. под {UiFormat.RateRange(rateMin, rateMax)}.", isError: false);
        }
        catch (ValidationException ex)
        {
            ClearResult();
            SetStatus(ex.Message, isError: true);
        }
    }

    public void Save()
    {
        if (_lastResult is null || !CanSave) return;

        try
        {
            var calculation = CalculationFactory.Create(
                _user.Id,
                _user.FullName,
                _lastProgram,
                null,
                _lastAmount,
                _lastMonths,
                _lastResult.PaymentType,
                _lastRateMin,
                _lastRateMax,
                _lastCommissionPercent,
                _lastResult);

            _calculations.Add(calculation);
            CanSave = false;
            SetStatus($"Расчёт №{calculation.Id} сохранён в историю.", isError: false);
        }
        catch (Exception ex)
        {
            SetStatus("Не удалось сохранить расчёт: " + ex.Message, isError: true);
        }
    }

    public void Reset()
    {
        _suppressInvalidation = true;
        SelectedProgram = Programs.FirstOrDefault();
        AmountText = "500 000";
        TermText = "36";
        RateMinText = "19,9";
        RateMaxText = "19,9";
        CommissionText = "0";
        PaymentTypeSelectedIndex = 0;
        SelectedTabIndex = 0;
        _suppressInvalidation = false;
        ClearResult();
        SetStatus("Параметры сброшены к значениям по умолчанию.", isError: false);
    }

    private bool _isDifferentiated;
    public bool IsDifferentiated { get => _isDifferentiated; private set => SetProperty(ref _isDifferentiated, value); }

    private void ApplyProgramDefaults(CreditProgram program)
    {
        _suppressInvalidation = true;
        RateMinText = program.RateMin.ToString("0.##", UiFormat.Ru);
        RateMaxText = program.RateMax.ToString("0.##", UiFormat.Ru);
        CommissionText = program.CommissionPercent.ToString("0.##", UiFormat.Ru);

        if (!InputValidator.TryParseMoney(AmountText, out var amount) || amount < program.MinAmount || amount > program.MaxAmount)
            AmountText = Math.Min(Math.Max(500_000m, program.MinAmount), program.MaxAmount).ToString("N0", UiFormat.Ru).Replace('\u00A0', ' ');
        if (!InputValidator.TryParseInt(TermText, out var months) || months < program.MinTermMonths || months > program.MaxTermMonths)
            TermText = Math.Min(Math.Max(36, program.MinTermMonths), program.MaxTermMonths).ToString();
        _suppressInvalidation = false;

        InvalidateResult($"Загружены условия программы: {program.BankName} — {program.Name}. Нажмите «Рассчитать».");
    }

    private void InvalidateResult(string? message = null)
    {
        if (_suppressInvalidation) return;
        if (_lastResult is not null)
        {
            CanSave = false;
            if (message is not null)
                SetStatus(message, isError: false);
            else if (HasResult)
                SetStatus("Параметры изменены — выполните расчёт повторно.", isError: false);
        }
        else if (message is not null)
        {
            SetStatus(message, isError: false);
        }
    }

    private void LoadPrograms(int? selectProgramId, bool selectFirst)
    {
        var previous = _suppressInvalidation;
        _suppressInvalidation = true;
        Programs.Clear();
        Programs.Add(new ProgramOption { Display = "Ручной расчёт (без привязки к программе)" });
        foreach (var program in _programs.GetAll(includeArchived: false).Where(p => p.IsActive))
        {
            var bank = UiFormat.ShortBankName(program.BankName);
            var cleanName = program.Name
                .Replace("«", string.Empty)
                .Replace("»", string.Empty)
                .Replace("Потребительский кредит", "Потребкредит")
                .Replace("Рефинансирование", "Рефинанс.");
            Programs.Add(new ProgramOption
            {
                Program = program,
                Display = $"{bank} · {cleanName}"
            });
        }

        var selected = selectProgramId.HasValue
            ? Programs.FirstOrDefault(o => o.Program?.Id == selectProgramId.Value)
            : null;
        SelectedProgram = selected ?? (selectFirst ? Programs[0] : Programs.FirstOrDefault(o => o.Program is null) ?? Programs[0]);
        _suppressInvalidation = previous;
    }

    private void ClearResult()
    {
        _lastResult = null;
        _lastProgram = null;
        HasResult = false;
        CanSave = false;
        Schedule.Clear();
        PaymentTitle = "Ежемесячный платёж";
        PaymentValue = "—";
        PaymentSubtitle = "Проверьте параметры и повторите расчёт";
        TotalPaidValue = "—";
        OverpaymentValue = "—";
        TotalCostValue = "—";
        CommissionSubtitle = "без единовременной комиссии";
        ResultSubtitle = string.Empty;
        LegendPrincipalText = "0 ₽";
        LegendInterestText = "0 ₽";
        LegendCommissionText = "0 ₽";
        IsDifferentiated = false;
        OnPropertiesChanged(nameof(ChartPrincipal), nameof(ChartInterest), nameof(ChartCommission));
    }

    private void SetStatus(string message, bool isError)
    {
        StatusMessage = message;
        StatusIsError = isError;
    }
}
