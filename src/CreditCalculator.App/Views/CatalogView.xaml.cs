using System.Windows.Controls;
using System.Windows.Input;
using CreditCalculator.App.ViewModels;

namespace CreditCalculator.App.Views;

public partial class CatalogView : UserControl
{
    public CatalogView() => InitializeComponent();

    private void ProgramsGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is CatalogViewModel vm && vm.CanManage && vm.SelectedProgram is not null && vm.EditCommand.CanExecute(null))
            vm.EditCommand.Execute(null);
    }
}
