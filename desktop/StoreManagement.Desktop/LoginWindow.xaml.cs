using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using Serilog;
using StoreManagement.Desktop.Localization;
using StoreManagement.Persistence.Application.Services;

namespace StoreManagement.Desktop;

public partial class LoginWindow : Window
{
    private readonly AuthorizationService _auth;
    private bool _busy;
    private bool? _setup;
    private static bool Ar => Loc.Instance.IsArabic;

    public LoginWindow(AuthorizationService auth)
    {
        _auth = auth;
        InitializeComponent();
        MaxHeight = SystemParameters.WorkArea.Height - 16;
        RenderLabels();
    }

    private void RenderLabels()
    {
        FlowDirection = Loc.Instance.FlowDirection;
        LanguageButton.Content = Loc.Instance.LanguageToggleLabel;
        Manager.Content = Ar ? "مدير النظام  ·  admin" : "Manager  ·  admin";
        Cashier.Content = Ar ? "الكاشير  ·  cashier" : "Cashier  ·  cashier";
        AccountLabel.Text = Ar ? "الحساب" : "Account";
        Staff.Content = Ar ? "حساب موظف" : "Staff account";
        NameLabel.Text = Ar ? "اسم المستخدم" : "Username";
        var setup = _setup == true;
        Heading.Text = setup ? Ar ? "إعداد حسابات المتجر" : "Set up store accounts"
                            : Ar ? "تسجيل الدخول" : "Sign in";
        Hint.Text = setup
            ? Ar ? "أول تشغيل على قاعدة البيانات دي. اختار كلمتي مرور مختلفتين، كل واحدة ٨ أحرف على الأقل. احتفظ بكلمة مرور المدير في مكان آمن."
                 : "First use of this database. Choose two different passwords of at least 8 characters each. Keep the manager password safe."
            : Ar ? "اختار حسابك واكتب كلمة المرور لفتح المتجر." : "Choose your account and enter your password.";
        PasswordLabel.Content = setup ? Ar ? "كلمة مرور المدير" : "Manager password" : Ar ? "كلمة المرور" : "Password";
        RepeatLabel.Content = Ar ? "تأكيد كلمة مرور المدير" : "Confirm manager password";
        RegisterLabel.Content = Ar ? "كلمة مرور الكاشير" : "Cashier password";
        ConfirmLabel.Content = Ar ? "تأكيد كلمة مرور الكاشير" : "Confirm cashier password";
        Submit.Content = _setup == null ? Ar ? "إعادة الاتصال" : "Reconnect"
            : setup ? Ar ? "حفظ الحسابات" : "Save accounts" : Ar ? "دخول" : "Sign in";
        RolePanel.Visibility = setup ? Visibility.Collapsed : Visibility.Visible;
        SetupPanel.Visibility = setup ? Visibility.Visible : Visibility.Collapsed;
        Fields.Visibility = _setup.HasValue ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SwitchLanguage(object sender, RoutedEventArgs e)
    {
        Loc.Instance.ToggleLanguage();
        RenderLabels();
    }

    private void AccountChanged(object sender, SelectionChangedEventArgs e)
    {
        Password?.Clear();
        if (StaffFields != null)
        {
            StaffFields.Visibility = Account.SelectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
            if (Account.SelectedIndex == 2) LoginName.Focus();
        }
        Error?.SetCurrentValue(TextBlock.TextProperty, "");
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_busy) e.Cancel = true;
        base.OnClosing(e);
    }

    private void OnLoaded(object sender, RoutedEventArgs e) => Submit_Click(sender, e);

    private async void Submit_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        _busy = true;
        Fields.IsEnabled = Submit.IsEnabled = LanguageButton.IsEnabled = false;
        Error.Text = "";
        try
        {
            if (_setup == null)
            {
                _setup = await _auth.NeedsSetupAsync();
                RenderLabels();
                return;
            }
            var password = Password.Password;
            if (_setup.Value)
            {
                var cashier = RegisterPassword.Password;
                if (password != Repeat.Password || cashier != Confirm.Password)
                {
                    Error.Text = Ar ? "تأكيد كلمة المرور مش مطابق." : "Password confirmation does not match.";
                    return;
                }
                if (!AuthorizationService.ValidPassword(password) || !AuthorizationService.ValidPassword(cashier) || password == cashier)
                {
                    Error.Text = Ar ? "اختار كلمتين مختلفتين من ٨ أحرف على الأقل." : "Use different passwords of at least 8 characters.";
                    return;
                }
                var result = await _auth.SetupAsync(password, cashier);
                if (result == LoginResult.Invalid)
                {
                    Error.Text = Ar ? "تعذّر إعداد الحسابات. راجع حالة الأدوار." : "Cannot configure accounts. Check the roles.";
                    return;
                }
                _setup = false;
                RenderLabels();
                Hint.Text = Ar ? "الحسابات جاهزة. سجّل الدخول بكلمة المرور." : "Accounts ready. Sign in with your password.";
                Password.Clear(); Repeat.Clear(); RegisterPassword.Clear(); Confirm.Clear();
                return;
            }
            var name = Account.SelectedIndex switch { 0 => "admin", 1 => "cashier", _ => LoginName.Text.Trim() };
            var login = await _auth.LoginAsync(name, password);
            Password.Clear();
            if (login == LoginResult.Success)
            {
                _busy = false;
                DialogResult = true;
                return;
            }
            Error.Text = login == LoginResult.Wait
                ? Ar ? "محاولات كتير. استنى ٣٠ ثانية." : "Too many attempts. Wait 30 seconds."
                : Ar ? "راجع الحساب وكلمة المرور." : "Check your account and password.";
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Desktop account operation failed");
            _setup = null;
            RenderLabels();
            Error.Text = Ar ? "تعذّر الوصول للحسابات. راجع اتصال SQL Server وترحيلات قاعدة المتجر." :
                "Cannot access accounts. Check SQL Server and store database migrations.";
        }
        finally
        {
            _busy = false;
            Fields.IsEnabled = Submit.IsEnabled = LanguageButton.IsEnabled = true;
            if (IsVisible) Password.Focus();
        }
    }
}
