using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace StoreManagement.Desktop;

// A dedicated WebView profile keeps the Windows terminal separate from the regular browser.
internal sealed class SharedStoreWindow : Window
{
    private readonly WebView2 browser = new();
    private readonly TextBlock message = new()
    {
        Text = "جاري فتح المتجر المشترك…",
        TextWrapping = TextWrapping.Wrap, Margin = new Thickness(30),
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
    };

    private readonly bool check;

    public SharedStoreWindow(bool check = false)
    {
        this.check = check;
        if (check)
        {
            Opacity = 0;
            ShowInTaskbar = false;
            ShowActivated = false;
        }
        Title = "دكّانجي | Dokkanji • المتجر المشترك";
        Width = 1200;
        Height = 800;
        WindowState = check ? WindowState.Normal : WindowState.Maximized;
        Content = message;
        Loaded += OpenStore;
        Closed += (_, _) => browser.Dispose();
    }

    private async void OpenStore(object sender, RoutedEventArgs args)
    {
        Loaded -= OpenStore;
        try
        {
            var address = Environment.GetEnvironmentVariable("SYSTEMSTORE_SHARED_URL") ?? "http://127.0.0.6:3027/";
            var origin = new Uri(address, UriKind.Absolute);
            if (origin.UserInfo.Length != 0 || origin.PathAndQuery != "/" || origin.Fragment.Length != 0 ||
                !(origin.Scheme == Uri.UriSchemeHttps || origin.Scheme == Uri.UriSchemeHttp && origin.IsLoopback))
                throw new InvalidOperationException("Use a local loopback address or an HTTPS store origin.");
            bool Allowed(string target) => Uri.TryCreate(target, UriKind.Absolute, out var uri) &&
                uri.GetLeftPart(UriPartial.Authority) == origin.GetLeftPart(UriPartial.Authority);

            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SystemStore", "SharedProfile");
            if (check) folder = Path.Combine(Path.GetTempPath(), "SharedTest-" + Guid.NewGuid());
            var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: folder);
            if (!IsLoaded) return;
            Content = browser;
            await browser.EnsureCoreWebView2Async(environment);
            var core = browser.CoreWebView2;
            core.Settings.IsPasswordAutosaveEnabled = false;
            core.Settings.IsGeneralAutofillEnabled = false;
            core.NavigationStarting += (_, e) => e.Cancel = !Allowed(e.Uri);
            core.NewWindowRequested += (_, e) => e.Handled = true;
            core.NavigationCompleted += (_, e) =>
            {
                if (!e.IsSuccess) ShowFailure();
            };
            if (check)
                core.WebResourceResponseReceived += (_, e) =>
                {
                    if (e.Request.Uri != new Uri(origin, "/api/v1/store/start").AbsoluteUri ||
                        e.Request.Method != "POST") return;
                    var code = e.Response.StatusCode is 401 or 200 ? 0 : 1;
                    Dispatcher.InvokeAsync(() => Application.Current.Shutdown(code));
                };
            core.Navigate(origin.AbsoluteUri);
        }
        catch (Exception error)
        {
            Serilog.Log.Error(error, "Could not open shared store");
            if (IsLoaded) ShowFailure();
        }
    }

    private void ShowFailure()
    {
        if (check)
        {
            Dispatcher.InvokeAsync(() => Application.Current.Shutdown(1));
            return;
        }
        message.Text = "تعذّر فتح المتجر المشترك. تأكد من تشغيل خادم المتجر وتثبيت Microsoft Edge WebView2، ثم افتح الاختصار مرة أخرى.";
        Content = message;
    }
}
