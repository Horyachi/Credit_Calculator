using System.Windows.Controls;
using System.Windows.Input;
using NPK.CreditCalculator.App.ViewModels;

namespace NPK.CreditCalculator.App.Views;

public partial class ComparisonView : UserControl
{
    public ComparisonView() => InitializeComponent();

    private void OffersGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is ComparisonViewModel vm && vm.SelectedRow is not null && vm.OpenInCalculatorCommand.CanExecute(null))
            vm.OpenInCalculatorCommand.Execute(null);
    }
}
