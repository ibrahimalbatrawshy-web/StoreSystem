using System.ComponentModel;
using System.Globalization;
using System.Windows;
using Microsoft.EntityFrameworkCore;
using Serilog;
using StoreManagement.Desktop.Localization;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Application.Interfaces;
using StoreManagement.Persistence.Application.Services;

namespace StoreManagement.Desktop;

public partial class OpenShiftWindow : Window
{
    private readonly IDbContextFactory<StoreDbContext> _factory;
    private readonly IAuthorizationService _operator;
    private static bool Ar => Loc.Instance.IsArabic;

    public OpenShiftWindow(IDbContextFactory<StoreDbContext> factory, IAuthorizationService current)
    {
        _factory = factory;
        _operator = current;
        InitializeComponent();
        FlowDirection = Loc.Instance.FlowDirection;
        Approval.Visibility = current.IsInRole(AppRole.Manager) ? Visibility.Collapsed : Visibility.Visible;
        PasswordLabel.Content = Ar ? "كلمة مرور المدير" : "Manager password";
        Hint.Text = Ar ? "اكتب المبلغ الموجود في الخزنة الافتراضية قبل البيع. السلة هتفضل زي ما هي."
                       : "Enter the cash in the default drawer before this sale. Your cart will stay intact.";
        Loaded += (_, _) => Balance.Focus();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!IsEnabled) e.Cancel = true;
        base.OnClosing(e);
    }

    private async void Open_Click(object sender, RoutedEventArgs e)
    {
        if (!IsEnabled) return;
        var input = Balance.Text.Trim().Replace('٫', '.');
        for (var digit = 0; digit < 10; digit++)
            input = input.Replace((char)('٠' + digit), (char)('0' + digit));
        if (!decimal.TryParse(input, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)
            || amount < 0 || decimal.Round(amount, 2) != amount)
        {
            Error.Text = Ar ? "اكتب رصيد بداية صحيح، زي 0 أو 150.50." : "Enter a valid opening balance, e.g. 0 or 150.50.";
            return;
        }

        IsEnabled = false;
        Error.Text = "";
        // Approval must never change the cashier's identity or invoice ownership.
        var approval = new AuthorizationService(_factory);
        try
        {
            await using var db = await _factory.CreateDbContextAsync();
            if (!await CashDrawer.OpenSessions(db).AnyAsync())
            {
                if (!await db.CashRegisters.AnyAsync(r => r.IsDefault && r.IsActive))
                {
                    Error.Text = Ar ? "لازم تفعّل خزنة افتراضية الأول." : "Configure an active default register first.";
                    return;
                }
                var manager = _operator;
                if (!manager.IsInRole(AppRole.Manager))
                {
                    var result = await approval.LoginAsync("admin", Password.Password);
                    if (result != LoginResult.Success || !approval.IsInRole(AppRole.Manager))
                    {
                        Error.Text = result == LoginResult.Wait
                            ? Ar ? "استنى ٣٠ ثانية قبل المحاولة تاني." : "Wait 30 seconds and retry."
                            : Ar ? "راجع كلمة مرور المدير." : "Check the manager password.";
                        return;
                    }
                    manager = approval;
                }
                await new FinancialPostingService(_factory, manager).OpenSessionAsync(amount);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Could not open POS shift");
            Error.Text = Ar ? "تعذّر فتح الوردية. راجع حالة الخزنة والاتصال وحاول تاني." : "Check the register and connection, then retry.";
            return;
        }
        finally
        {
            approval.SignOut();
            Password.Clear();
            IsEnabled = true;
        }
        DialogResult = true;
    }
}
