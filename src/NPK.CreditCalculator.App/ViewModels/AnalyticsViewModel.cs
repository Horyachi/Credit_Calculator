using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Media;
using NPK.CreditCalculator.App.Controls;
using NPK.CreditCalculator.Core;
using NPK.CreditCalculator.Data;

namespace NPK.CreditCalculator.App.ViewModels;

public sealed class TypeSummaryVm
{
    public string TypeName { get; init; } = string.Empty;
    public string CountText { get; init; } = string.Empty;
    public string AvgRateText { get; init; } = string.Empty;
    public string ShareText { get; init; } = string.Empty;
}

public sealed class AnalyticsViewModel : ObservableObject
{
    private readonly ProgramRepository _programs;
    private readonly User _user;

    private static readonly Brush BestBrush = CreateBrush(217, 164, 65);
    private static readonly Brush TealBrush = CreateBrush(24, 138, 141);
    private static readonly Brush LightTealBrush = CreateBrush(92, 176, 178);
    private static readonly Brush PaleTealBrush = CreateBrush(160, 208, 209);

    public AnalyticsViewModel(ProgramRepository programs, User user)
    {
        _programs = programs;
        _user = user;
        PaymentTypes = new[] { "Аннуитетный", "Дифференцированный" };
        AnalyzeCommand = new RelayCommand(Analyze);
        Analyze();
    }

    public IReadOnlyList<string> PaymentTypes { get; }
    public ObservableCollection<ChartItem> TopOffers { get; } = new();
    public ObservableCollection<TypeSummaryVm> TypeSummaries { get; } = new();

    private string _amountText = "500 000";
    public string AmountText { get => _amountText; set => SetProperty(ref _amountText, value); }

    private string _termText = "36";
    public string TermText { get => _termText; set => SetProperty(ref _termText, value); }

    private int _paymentTypeSelectedIndex;
    public int PaymentTypeSelectedIndex { get => _paymentTypeSelectedIndex; set => SetProperty(ref _paymentTypeSelectedIndex, value); }

    private string _offersCountText = "0";
    public string OffersCountText { get => _offersCountText; private set => SetProperty(ref _offersCountText, value); }

    private string _averageRateText = "—";
    public string AverageRateText { get => _averageRateText; private set => SetProperty(ref _averageRateText, value); }

    private string _bestCostText = "—";
    public string BestCostText { get => _bestCostText; private set => SetProperty(ref _bestCostText, value); }

    private string _bestCostSubtitle = string.Empty;
    public string BestCostSubtitle { get => _bestCostSubtitle; private set => SetProperty(ref _bestCostSubtitle, value); }

    private string _savingsText = "—";
    public string SavingsText { get => _savingsText; private set => SetProperty(ref _savingsText, value); }

    private string _savingsSubtitle = string.Empty;
    public string SavingsSubtitle { get => _savingsSubtitle; private set => SetProperty(ref _savingsSubtitle, value); }

    private string _chartTitle = "Топ-5 предложений по полной переплате";
    public string ChartTitle { get => _chartTitle; private set => SetProperty(ref _chartTitle, value); }

    private string _chartSubtitle = string.Empty;
    public string ChartSubtitle { get => _chartSubtitle; private set => SetProperty(ref _chartSubtitle, value); }

    private string _conclusionText = string.Empty;
    public string ConclusionText { get => _conclusionText; private set => SetProperty(ref _conclusionText, value); }

    private string _statusMessage = string.Empty;
    public string StatusMessage { get => _statusMessage; private set { if (SetProperty(ref _statusMessage, value)) OnPropertyChanged(nameof(HasStatus)); } }
    public bool HasStatus => !string.IsNullOrWhiteSpace(StatusMessage);

    private bool _statusIsError;
    public bool StatusIsError { get => _statusIsError; private set => SetProperty(ref _statusIsError, value); }

    public ICommand AnalyzeCommand { get; }

    public void Analyze()
    {
        try
        {
            if (!InputValidator.TryParseMoney(AmountText, out var amount))
                throw new ValidationException("Введите корректную сумму кредита, например 500 000.");
            if (!InputValidator.TryParseInt(TermText, out var months))
                throw new ValidationException("Введите срок кредита целым числом месяцев, например 36.");
            InputValidator.ValidateCalculationInputs(amount, months, 0m, 0m, 0m);

            var paymentType = PaymentTypeSelectedIndex == 1 ? PaymentType.Differentiated : PaymentType.Annuity;
            var all = _programs.GetAll(includeArchived: false).Where(p => p.IsActive).ToList();
            var compared = ProgramCatalog.Compare(all, amount, months, paymentType);

            TopOffers.Clear();
            var top = compared.Take(5).ToList();
            for (var i = 0; i < top.Count; i++)
            {
                var row = top[i];
                TopOffers.Add(new ChartItem
                {
                    Label = BuildLabel(row.Program),
                    Value = (double)row.Result.TotalCostMin,
                    ValueText = UiFormat.Money(row.Result.TotalCostMin),
                    Fill = i == 0 ? BestBrush : i == 1 ? TealBrush : i == 2 ? LightTealBrush : PaleTealBrush,
                    IsHighlighted = i == 0
                });
            }

            OffersCountText = compared.Count.ToString();
            ChartSubtitle = $"{UiFormat.Money(amount)} · {months} мес. · {paymentType.ToRussian().ToLowerInvariant()} платёж";
            BuildTypeSummaries(all);

            if (compared.Count == 0)
            {
                AverageRateText = all.Count > 0 ? UiFormat.Percent(all.Average(p => p.RateMin)) : "—";
                BestCostText = "—";
                BestCostSubtitle = "нет подходящих предложений";
                SavingsText = "—";
                SavingsSubtitle = "измените сумму или срок";
                ConclusionText = "Для выбранных параметров в каталоге нет подходящих активных предложений. Увеличьте срок или измените сумму кредита.";
                StatusMessage = "Подходящих предложений для анализа не найдено.";
                StatusIsError = false;
                return;
            }

            AverageRateText = UiFormat.Percent(all.Average(p => p.RateMin));
            var best = compared[0];
            var worst = compared[^1];
            BestCostText = UiFormat.Money(best.Result.TotalCostMin);
            BestCostSubtitle = $"{best.Program.BankName} · {best.Program.RateDisplay}";
            var savings = worst.Result.TotalCostMin - best.Result.TotalCostMin;
            SavingsText = UiFormat.Money(savings);
            SavingsSubtitle = compared.Count > 1 ? "между лучшим и худшим предложением" : "в выборке одно предложение";
            ConclusionText = compared.Count > 1
                ? $"Минимальную полную переплату предлагает {best.Program.BankName} — «{best.Program.Name}» ({best.Program.RateDisplay}). Разница с наиболее дорогим предложением выборки достигает {UiFormat.Money(savings)}."
                : $"В выборке доступно одно предложение: {best.Program.BankName} — «{best.Program.Name}» ({best.Program.RateDisplay}).";
            StatusMessage = string.Empty;
            StatusIsError = false;
        }
        catch (ValidationException ex)
        {
            TopOffers.Clear();
            OffersCountText = "0";
            AverageRateText = "—";
            BestCostText = "—";
            BestCostSubtitle = string.Empty;
            SavingsText = "—";
            SavingsSubtitle = string.Empty;
            ConclusionText = "Исправьте параметры анализа и нажмите «Рассчитать».";
            StatusMessage = ex.Message;
            StatusIsError = true;
        }
    }

    private void BuildTypeSummaries(List<CreditProgram> all)
    {
        TypeSummaries.Clear();
        var total = Math.Max(1, all.Count);
        foreach (var type in Enum.GetValues<ProgramType>())
        {
            var group = all.Where(p => p.Type == type).ToList();
            if (group.Count == 0) continue;
            TypeSummaries.Add(new TypeSummaryVm
            {
                TypeName = type.ToRussian(),
                CountText = $"{group.Count} {RussianProgramWord(group.Count)}",
                AvgRateText = "средняя ставка " + UiFormat.Percent(group.Average(p => p.RateMin)),
                ShareText = $"{Math.Round(group.Count * 100.0 / total)}%"
            });
        }
    }

    private static string RussianProgramWord(int count)
    {
        var mod10 = count % 10;
        var mod100 = count % 100;
        if (mod10 == 1 && mod100 != 11) return "программа";
        if (mod10 is >= 2 and <= 4 && (mod100 < 12 || mod100 > 14)) return "программы";
        return "программ";
    }

    private static string BuildLabel(CreditProgram program)
    {
        var bank = UiFormat.ShortBankName(program.BankName);
        var quoted = UiFormat.ExtractQuoted(program.Name);
        var detail = program.Type switch
        {
            ProgramType.Consumer => string.IsNullOrEmpty(quoted) ? "Потребкредит" : quoted,
            ProgramType.Auto => string.IsNullOrEmpty(quoted) ? "Автокредит" : "Авто " + quoted,
            ProgramType.Mortgage => string.IsNullOrEmpty(quoted) ? "Ипотека" : "Ипотека " + quoted,
            ProgramType.Refinance => string.IsNullOrEmpty(quoted) ? "Рефинанс." : "Рефинанс. " + quoted,
            _ => program.Name
        };
        var label = $"{bank} · {detail}";
        return label.Length > 35 ? label[..34].TrimEnd() + "…" : label;
    }

    private static Brush CreateBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}
