using System.Windows;
using StoreManagement.Persistence.Application.Services;
using StoreManagement.Desktop.Localization;
using StoreManagement.Desktop.ViewModels;

namespace StoreManagement.Desktop;

public partial class MainWindow : Window
{
    public bool SignOutRequested { get; private set; }

    private void SignOut_Click(object sender, RoutedEventArgs e)
    {
        var ar = Loc.Instance.IsArabic;
        if (AsyncRelayCommand.IsBusy)
        {
            MessageBox.Show(this, ar ? "استنى لحد ما العملية الحالية تخلص." : "Please wait for the current operation to finish.", "دكّانجي | Dokkanji");
            return;
        }
        if (MessageBox.Show(this, ar ? "تسجيل الخروج؟ أي سلة أو تغييرات غير محفوظة هتتمسح." :
            "Sign out and discard the current cart and unsaved changes?", "دكّانجي | Dokkanji",
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        SignOutRequested = true;
        Close();
    }

    private readonly StaffService _staff;
    private void Team_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel { IsManager: true } && !AsyncRelayCommand.IsBusy)
            new TeamWindow(_staff) { Owner = this }.ShowDialog();
    }

    private readonly BusinessReportService _reports;
    private void Reports_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel { IsManager: true } && !AsyncRelayCommand.IsBusy)
            new BusinessWindow(_reports) { Owner = this }.ShowDialog();
    }

    private readonly ControlService control;
    private void Control_Click(object sender,RoutedEventArgs e)
    {
        if(DataContext is MainViewModel {IsManager:true} && !AsyncRelayCommand.IsBusy)
            new ControlWindow(control,_staff){Owner=this}.ShowDialog();
    }

    public MainWindow(StaffService staff, BusinessReportService reports,ControlService service)
    {
        control=service;
        _reports = reports;
        _staff = staff;
        InitializeComponent();
    }
}
