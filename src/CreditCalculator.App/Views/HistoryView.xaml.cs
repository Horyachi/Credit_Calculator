using System.Windows.Controls;
using System.Windows.Input;
using CreditCalculator.App.ViewModels;

namespace CreditCalculator.App.Views;

public partial class HistoryView : UserControl
{
    public HistoryView() => InitializeComponent();

    private void HistoryGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is HistoryViewModel vm && vm.SelectedCalculation is not null && vm.OpenCommand.CanExecute(null))
            vm.OpenCommand.Execute(null);
    }
}
