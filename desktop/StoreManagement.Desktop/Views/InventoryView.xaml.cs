using System.Windows.Controls;
using System.Windows;
using StoreManagement.Desktop.ViewModels;

namespace StoreManagement.Desktop.Views;

public partial class InventoryView : UserControl
{
    public InventoryView() => InitializeComponent();

    private void Count_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is InventoryViewModel vm && !AsyncRelayCommand.IsBusy &&
            new CountWindow(vm.Counts) { Owner = Window.GetWindow(this) }.ShowDialog() == true)
            vm.RefreshCommand.Execute(null);
    }
}
