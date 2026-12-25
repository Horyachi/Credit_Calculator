using System.Collections.ObjectModel;
using System.Windows.Input;
using NPK.CreditCalculator.Core;
using NPK.CreditCalculator.Data;

namespace NPK.CreditCalculator.App.ViewModels;

public sealed class TopOfferVm
{
    public int Rank { get; init; }
    public string RankLabel => $"№{Rank}";
    public string BankName { get; init; } = string.Empty;
    public string ProgramName { get; init; } = string.Empty;
    public string RateText { get; init; } = string.Empty;
    public string PaymentText { get; init; } = string.Empty;
    public string TotalCostText { get; init; } = string.Empty;
    public bool IsBest => Rank == 1;
}

public sealed class DashboardViewModel : ObservableObject
{
    private readonly ProgramRepository _programs;
    private readonly CalculationRepository _calculations;
    private readonly User _user;

    public DashboardViewModel(ProgramRepository programs, CalculationRepository calculations, User user, Action<string> navigate)
    {
        _programs = programs;
        _calculations = calculations;
        _user = user;

        OpenCalculatorCommand = new RelayCommand(() => navigate("calculator"));
        OpenComparisonCommand = new RelayCommand(() => navigate("comparison"));
        OpenHistoryCommand = new RelayCommand(() => navigate("history"));
        OpenCatalogCommand = new RelayCommand(() => navigate("catalog"));
    }

    public string GreetingText
    {
        get
        {
            var parts = _user.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var name = parts.Length >= 2 ? parts[1] : _user.FullName;
            return $"Добрый день, {name}!";
        }
    }

    public string TodayText
    {
        get
        {
            var text = DateTime.Now.ToString("D", UiFormat.Ru);
            return char.ToUpper(text[0], UiFormat.Ru) + text[1..];
        }
    }

    public string IntroText => "Сравните кредитные предложения, рассчитайте платежи и сохраните решение в истории.";

    private int _offersCount;
    public int OffersCount { get => _offersCount; private set => SetProperty(ref _offersCount, value); }

    private int _banksCount;
    public int BanksCount { get => _banksCount; private set => SetProperty(ref _banksCount, value); }

    private int _calculationsCount;
    public int CalculationsCount { get => _calculationsCount; private set => SetProperty(ref _calculationsCount, value); }

    private string _bestRateText = "—";
    public string BestRateText { get => _bestRateText; private set => SetProperty(ref _bestRateText, value); }

    private string _bestRateSubtitle = string.Empty;
    public string BestRateSubtitle { get => _bestRateSubtitle; private set => SetProperty(ref _bestRateSubtitle, value); }

    private string _calculationsSubtitle = string.Empty;
    public string CalculationsSubtitle { get => _calculationsSubtitle; private set => SetProperty(ref _calculationsSubtitle, value); }

    public ObservableCollection<TopOfferVm> TopOffers { get; } = new();
    public ObservableCollection<Calculation> RecentCalculations { get; } = new();

    private bool _hasRecent;
    public bool HasRecent { get => _hasRecent; private set => SetProperty(ref _hasRecent, value); }

    public bool HasTopOffers => TopOffers.Count > 0;

    public ICommand OpenCalculatorCommand { get; }
    public ICommand OpenComparisonCommand { get; }
    public ICommand OpenHistoryCommand { get; }
    public ICommand OpenCatalogCommand { get; }

    public void Refresh()
    {
        var all = _programs.GetAll();
        var active = all.Where(p => p.IsActive).ToList();
        OffersCount = active.Count;
        BanksCount = active.Select(p => p.BankName).Distinct(StringComparer.OrdinalIgnoreCase).Count();

        var scoped = _calculations.GetAll(AccessControl.CanViewAllCalculations(_user.Role) ? null : _user.Id);
        CalculationsCount = scoped.Count;
        CalculationsSubtitle = AccessControl.CanViewAllCalculations(_user.Role) ? "сохранено всеми пользователями" : "сохранено вами";

        RecentCalculations.Clear();
        foreach (var calculation in scoped.Take(5))
            RecentCalculations.Add(calculation);
        HasRecent = RecentCalculations.Count > 0;
        OnPropertyChanged(nameof(HasRecent));

        TopOffers.Clear();
        var compared = ProgramCatalog.Compare(active, 500_000m, 36, PaymentType.Annuity).Take(3).ToList();
        foreach (var row in compared)
        {
            TopOffers.Add(new TopOfferVm
            {
                Rank = row.Rank,
                BankName = row.Program.BankName,
                ProgramName = row.Program.Name,
                RateText = row.Program.RateDisplay,
                PaymentText = UiFormat.Money(row.Result.FirstPaymentMin) + " / мес.",
                TotalCostText = UiFormat.Money(row.Result.TotalCostMin)
            });
        }
        OnPropertyChanged(nameof(HasTopOffers));

        var best = active.OrderBy(p => p.RateMin).FirstOrDefault();
        if (best is not null)
        {
            BestRateText = "от " + UiFormat.Percent(best.RateMin);
            BestRateSubtitle = UiFormat.ShortBankName(best.BankName) + " · " + UiFormat.ShortProgramName(best.Name, 28);
        }
        else
        {
            BestRateText = "—";
            BestRateSubtitle = "нет активных программ";
        }
    }
}
