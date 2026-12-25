using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Media;
using NPK.CreditCalculator.Core;
using NPK.CreditCalculator.Data;

namespace NPK.CreditCalculator.App.ViewModels;

public sealed class NavigationItem
{
    public string Key { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public Geometry IconData { get; init; } = Geometry.Empty;
    public bool IsAdminOnly { get; init; }
}

public sealed class MainViewModel : ObservableObject
{
    private readonly User _user;

    public MainViewModel(User user, DatabaseContext db)
    {
        _user = user;
        var userRepo = new UserRepository(db);
        var programRepo = new ProgramRepository(db);
        var calculationRepo = new CalculationRepository(db);

        Dashboard = new DashboardViewModel(programRepo, calculationRepo, user, key => Navigate(key));
        Calculator = new CalculatorViewModel(programRepo, calculationRepo, user);
        Comparison = new ComparisonViewModel(programRepo, calculationRepo, user);
        Comparison.OpenInCalculatorRequested += (program, amount, months, paymentType) =>
        {
            Calculator.LoadFromProgram(program, amount, months, paymentType);
            Navigate("calculator");
        };
        Catalog = new CatalogViewModel(programRepo, user);
        History = new HistoryViewModel(calculationRepo, user);
        Analytics = new AnalyticsViewModel(programRepo, user);
        Users = new UsersViewModel(userRepo, user);

        NavigationItems = new ObservableCollection<NavigationItem>();
        foreach (var item in BuildNavigation(user.Role))
            NavigationItems.Add(item);

        NavigateCommand = new RelayCommand(parameter =>
        {
            if (parameter is string key) Navigate(key);
        });
        LogoutCommand = new RelayCommand(() => LogoutRequested?.Invoke());

        Navigate("dashboard");
    }

    public event Action? LogoutRequested;

    public string UserFullName => _user.FullName;
    public string UserRoleName => _user.Role.ToRussian();
    public string UserInitials
    {
        get
        {
            var parts = _user.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return "?";
            if (parts.Length == 1) return parts[0][..1].ToUpperInvariant();
            return (parts[0][..1] + parts[1][..1]).ToUpperInvariant();
        }
    }
    public string TodayText => DateTime.Now.ToString("dd.MM.yyyy");
    public bool IsAdmin => AccessControl.CanManageUsers(_user.Role);

    public ObservableCollection<NavigationItem> NavigationItems { get; }

    public DashboardViewModel Dashboard { get; }
    public CalculatorViewModel Calculator { get; }
    public ComparisonViewModel Comparison { get; }
    public CatalogViewModel Catalog { get; }
    public HistoryViewModel History { get; }
    public AnalyticsViewModel Analytics { get; }
    public UsersViewModel Users { get; }

    private ObservableObject? _currentPage;
    public ObservableObject? CurrentPage { get => _currentPage; private set => SetProperty(ref _currentPage, value); }

    private NavigationItem? _selectedNavigation;
    public NavigationItem? SelectedNavigation
    {
        get => _selectedNavigation;
        set
        {
            if (SetProperty(ref _selectedNavigation, value) && value is not null && value.Key != _currentKey)
                Navigate(value.Key, updateSelection: false);
        }
    }

    private string _pageTitle = string.Empty;
    public string PageTitle { get => _pageTitle; private set => SetProperty(ref _pageTitle, value); }

    private string _pageSubtitle = string.Empty;
    public string PageSubtitle { get => _pageSubtitle; private set => SetProperty(ref _pageSubtitle, value); }

    private string _currentKey = string.Empty;
    public string CurrentKey { get => _currentKey; private set => SetProperty(ref _currentKey, value); }

    public ICommand NavigateCommand { get; }
    public ICommand LogoutCommand { get; }

    public void Navigate(string key, bool updateSelection = true)
    {
        switch (key)
        {
            case "dashboard":
                Dashboard.Refresh();
                CurrentPage = Dashboard;
                PageTitle = Dashboard.GreetingText;
                PageSubtitle = Dashboard.TodayText + " · " + Dashboard.IntroText;
                break;
            case "calculator":
                Calculator.RefreshPrograms();
                CurrentPage = Calculator;
                PageTitle = "Кредитный калькулятор";
                PageSubtitle = "Рассчитайте платежи, переплату и график погашения по выбранной программе или вручную.";
                break;
            case "comparison":
                CurrentPage = Comparison;
                PageTitle = "Подбор предложений";
                PageSubtitle = "Сравните доступные программы по платежу и полной переплате с учётом ставки и комиссии.";
                if (Comparison.Rows.Count == 0 && string.IsNullOrEmpty(Comparison.StatusText))
                    Comparison.Calculate();
                break;
            case "catalog":
                Catalog.Refresh();
                CurrentPage = Catalog;
                PageTitle = "Каталог кредитов";
                PageSubtitle = "Банки, кредитные программы, ставки и условия. Доступен поиск, фильтрация и экспорт.";
                break;
            case "history":
                History.Refresh();
                CurrentPage = History;
                PageTitle = "История расчётов";
                PageSubtitle = "Сохранённые расчёты с возможностью открыть график, выгрузить CSV или распечатать отчёт.";
                break;
            case "analytics":
                Analytics.Analyze();
                CurrentPage = Analytics;
                PageTitle = "Аналитика";
                PageSubtitle = "Сводные показатели каталога и рейтинг лучших предложений по выбранным параметрам.";
                break;
            case "users":
                if (!IsAdmin) return;
                Users.Refresh();
                CurrentPage = Users;
                PageTitle = "Пользователи";
                PageSubtitle = "Управление учётными записями, ролями и доступом к информационной системе.";
                break;
            default:
                return;
        }

        CurrentKey = key;
        if (updateSelection)
            SelectedNavigation = NavigationItems.FirstOrDefault(i => i.Key == key);
    }

    private static IEnumerable<NavigationItem> BuildNavigation(UserRole role)
    {
        yield return new NavigationItem { Key = "dashboard", Title = "Обзор", IconData = Geometry.Parse("M3 9.5 12 3l9 6.5V20a1 1 0 0 1-1 1h-5v-6H9v6H4a1 1 0 0 1-1-1V9.5Z") };
        yield return new NavigationItem { Key = "calculator", Title = "Калькулятор", IconData = Geometry.Parse("M7 3h10a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2Zm2 4h6M8 11h.01M12 11h.01M16 11h.01M8 15h.01M12 15h.01M16 15h.01M8 19h6") };
        yield return new NavigationItem { Key = "comparison", Title = "Подбор предложений", IconData = Geometry.Parse("M4 19V9m6 10V5m6 14v-7m5 7H2") };
        yield return new NavigationItem { Key = "catalog", Title = "Каталог кредитов", IconData = Geometry.Parse("M4 5h16a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V7a2 2 0 0 1 2-2Zm0 4h20M6 15h4") };
        yield return new NavigationItem { Key = "history", Title = "История расчётов", IconData = Geometry.Parse("M12 8v5l3 2m6-2a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z") };
        yield return new NavigationItem { Key = "analytics", Title = "Аналитика", IconData = Geometry.Parse("M4 18 10 12l4 3 6-8m0 0h-5m5 0v5") };
        if (AccessControl.CanManageUsers(role))
            yield return new NavigationItem { Key = "users", Title = "Пользователи", IconData = Geometry.Parse("M16 20v-1.5a4 4 0 0 0-4-4H7a4 4 0 0 0-4 4V20M9.5 10.5a3.5 3.5 0 1 0 0-7 3.5 3.5 0 0 0 0 7ZM21 20v-1.5a4 4 0 0 0-3-3.87M16.5 3.6a3.5 3.5 0 0 1 0 6.8"), IsAdminOnly = true };
    }
}
