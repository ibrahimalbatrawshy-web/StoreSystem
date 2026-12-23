using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using StoreManagement.Desktop.Localization;
using StoreManagement.Persistence.Application.Interfaces;
using StoreManagement.Persistence.Application.Services;

namespace StoreManagement.Desktop;

public partial class TeamWindow : Window
{
    private readonly StaffService staff;
    private List<ActivityRow> activity = [];
    private StaffRow? selected;
    private bool busy;
    private static string T(string ar, string en) => Loc.Instance.IsArabic ? ar : en;
    private static string Position(AppRole role) => role switch
    {
        AppRole.Admin => T("صاحب النظام", "Owner"),
        AppRole.Manager => T("مدير", "Manager"),
        AppRole.Cashier => T("كاشير", "Cashier"),
        _ => "—"
    };

    public TeamWindow(StaffService service)
    {
        staff = service;
        InitializeComponent();
        FlowDirection = Loc.Instance.FlowDirection;
        Title = Heading.Text = Loc.Instance["Team"];
        Team.Header = T("أداء الفريق", "Team performance");
        Activity.Header = T("سجل النشاط", "Activity log");
        Summary.Text = T("كل الفترات • المرتجع بيتخصم من مبيعات صاحب الفاتورة الأصلية. الفواتير من غير مستخدم مش محسوبة.",
            "All time • Refunds count against the original seller. Unassigned sales are excluded.");
        ActivityHint.Text = T("آخر ٢٥٠ عملية مسجلة على الديسكتوب", "Latest 250 recorded desktop events");
        Editor.Visibility = staff.IsOwner ? Visibility.Visible : Visibility.Collapsed;
        Reload.Content = T("تحديث", "Refresh");
        NameLabel.Text = T("اسم المستخدم", "Username");
        RoleLabel.Text = T("الصلاحية", "Role");
        Role.ItemsSource = new[] { Position(AppRole.Cashier), Position(AppRole.Manager) };
        Enabled.Content = T("حساب نشط", "Active account");
        NewAccount.Content = T("حساب جديد", "New account");
        Column(Employees, T("الموظف", "User"), "Row.Name", 1.6);
        Column(Employees, T("الصلاحية", "Role"), "Position");
        Column(Employees, T("الحالة", "Status"), "State");
        Column(Employees, T("الفواتير", "Invoices"), "Row.Invoices");
        Column(Employees, T("المبيعات", "Sales"), "Row.Gross", 1.2, "N2");
        Column(Employees, T("المرتجع", "Refunds"), "Row.Refunds", 1.2, "N2");
        Column(Employees, T("الصافي", "Net"), "Row.Net", 1.2, "N2");
        Column(Events, T("التوقيت", "Local time"), "Time", 1.4, "yyyy-MM-dd HH:mm");
        Column(Events, T("المستخدم", "User"), "Actor");
        Column(Events, T("العملية", "Action"), "Action", 1.4);
        Column(Events, T("المرجع", "Reference"), "Reference", 2);
        Column(Events, T("سبب الجرد", "Count reason"), "Reason", 1.5);
        Loaded += async (_, _) => await RunAsync(false);
        Closing += (_, e) => e.Cancel = busy;
    }

    private static void Column(DataGrid grid, string title, string path, double width = 1, string? format = null) =>
        grid.Columns.Add(new DataGridTextColumn { Header = title, Width = new DataGridLength(width, DataGridLengthUnitType.Star),
            Binding = new Binding(path) { StringFormat = format }, MinWidth = 80 });

    private sealed record Member(StaffRow Row, string Position, string State);

    private void Edit(StaffRow? row)
    {
        selected = row;
        Username.Text = row?.Name ?? "";
        Username.IsReadOnly = row != null;
        Secret.Clear();
        Role.SelectedIndex = row?.Role == AppRole.Manager ? 1 : 0;
        Role.IsEnabled = row?.Editable != false && row?.Name != "cashier";
        Enabled.IsChecked = row?.Enabled ?? true;
        Enabled.IsEnabled = Secret.IsEnabled = Save.IsEnabled = row?.Editable != false;
        Save.Content = row == null ? T("إضافة موظف", "Add staff") : T("حفظ التغييرات", "Save changes");
        PasswordLabel.Text = row == null ? T("كلمة المرور (٨ أحرف على الأقل)", "Password (8+ characters)") :
            T("كلمة مرور جديدة (اختياري)", "New password (optional)");
    }

    private void New_Click(object sender, RoutedEventArgs e)
    {
        Employees.UnselectAll();
        Edit(null);
        Username.Focus();
    }

    private void Selection_Changed(object sender, SelectionChangedEventArgs e) => Edit((Employees.SelectedItem as Member)?.Row);
    private async void Reload_Click(object sender, RoutedEventArgs e) => await RunAsync(false);
    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (selected != null && MessageBox.Show(this, T($"حفظ تغييرات حساب {selected.Name}؟", $"Save changes to {selected.Name}?"),
            Title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        await RunAsync(true);
    }

    private async Task RunAsync(bool save)
    {
        if (busy) return;
        busy = true;
        Reload.IsEnabled = Tabs.IsEnabled = false;
        Status.Text = T("جاري التنفيذ…", "Working…");
        var saved = false;
        try
        {
            if (save)
            {
                await staff.SaveAsync(selected, Username.Text, Role.SelectedIndex == 1 ? AppRole.Manager : AppRole.Cashier,
                    Enabled.IsChecked == true, Secret.Password);
                saved = true;
                Secret.Clear();
            }
            var rows = await staff.ListAsync();
            Employees.ItemsSource = rows.Select(r => new Member(r, Position(r.Role),
                r.Enabled ? T("نشط", "Active") : T("موقوف", "Disabled"))).ToList();
            Edit(null);
            activity = await staff.ActivityAsync();
            Filter.ItemsSource = new[] { T("كل العمليات", "All actions") }.Concat(activity.Select(a => ActionName(a.Action)).Distinct()).ToArray();
            Filter.SelectedIndex = 0;
            RefreshEvents();
            Status.Text = saved ? T("تم حفظ الحساب.", "Account saved.") : "";
        }
        catch (ArgumentException)
        {
            Status.Text = T("اختار اسم غير مكرر وكلمة مرور من ٨ إلى ١٢٨ حرف.", "Use a unique name and an 8–128 character password.");
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Team operation failed");
            Status.Text = saved ? T("تم الحفظ. حدّث القائمة.", "Saved. Refresh the list.") :
                T("تعذّر التنفيذ. حدّث البيانات وراجع صلاحيات الحساب.", "Action failed. Refresh the list and check your permissions.");
        }
        finally { Reload.IsEnabled = Tabs.IsEnabled = true; busy = false; }
    }

    private void Filter_Changed(object sender, SelectionChangedEventArgs e) => RefreshEvents();

    private void RefreshEvents() =>
        Events.ItemsSource = activity.Select(a => a with { Action = ActionName(a.Action) })
            .Where(a => Filter.SelectedIndex <= 0 || a.Action == Filter.SelectedItem as string).ToList();

    private static string ActionName(string code) => code switch
    {
        "Login" => T("تسجيل دخول", "Sign in"), "Sale" => T("بيع", "Sale"), "Return" => T("مرتجع", "Return"),
        "CreateManager" => T("إضافة مدير", "Add manager"), "CreateCashier" => T("إضافة كاشير", "Add cashier"),
        "MakeManager" => T("تعيين مدير", "Assign manager"), "MakeCashier" => T("تعيين كاشير", "Assign cashier"),
        "Enable" => T("تفعيل حساب", "Enable account"), "Disable" => T("إيقاف حساب", "Disable account"),
        "ResetPassword" => T("تغيير كلمة المرور", "Reset password"),
        "OpenShift" => T("فتح وردية", "Open shift"), "CloseShift" => T("إغلاق وردية", "Close shift"),
        "Expense" => T("مصروف", "Expense"), "CustomerPayment" => T("تحصيل عميل", "Customer payment"),
        "StockCount" => T("جرد فعلي", "Physical count"),
        "SupplierPayment" => T("سداد مورد", "Supplier payment"), "Purchase" => T("شراء", "Purchase"),
        "CreateSupplier" => T("إضافة مورد", "Add supplier"), "CreateCustomer" => T("إضافة عميل", "Add customer"),
        "CreateProduct" => T("إضافة صنف", "Add product"), "UpdateProduct" => T("تعديل صنف", "Edit product"),
        "DeleteProduct" => T("إيقاف صنف", "Deactivate product"),
        _ => code
    };
}
