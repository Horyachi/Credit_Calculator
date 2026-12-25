using System.Windows;
using NPK.CreditCalculator.App.ViewModels;
using NPK.CreditCalculator.Core;
using NPK.CreditCalculator.Data;

namespace NPK.CreditCalculator.App.Views;

public partial class MainWindow : Window
{
    public MainViewModel ViewModel { get; }
    public bool LogoutRequestedFlag { get; private set; }
    public FrameworkElement CaptureRoot => RootGrid;

    public MainWindow(User user, DatabaseContext db)
    {
        InitializeComponent();
        ViewModel = new MainViewModel(user, db);
        DataContext = ViewModel;
        ViewModel.LogoutRequested += () =>
        {
            LogoutRequestedFlag = true;
            Close();
        };
    }
}
