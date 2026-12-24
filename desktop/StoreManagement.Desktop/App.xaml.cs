using System.IO;
using System.Windows;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using StoreManagement.Desktop.Services;
using StoreManagement.Desktop.ViewModels;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Application.Interfaces;
using StoreManagement.Persistence.Application.Services;

namespace StoreManagement.Desktop;

public partial class App : Application
{
    private const string ConnectionString =
        "Server=(localdb)\\mssqllocaldb;Database=StoreManagement;Trusted_Connection=True;TrustServerCertificate=True";

    public IServiceProvider Services { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var logPath = Path.Combine(AppContext.BaseDirectory, "logs", "store-.log");
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(logPath, rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14)
            .CreateLogger();

        if (e.Args is ["--shared"] or ["--check-shared"])
        {
            new SharedStoreWindow(e.Args[0] == "--check-shared").Show();
            return;
        }
        var services = new ServiceCollection();
        services.AddLogging(builder =>
        {
            builder.ClearProviders();
            builder.AddSerilog(dispose: true);
        });

        var config = Path.Combine(AppContext.BaseDirectory, "store.connection");
        var connectionString = File.Exists(config) ? File.ReadAllText(config).Trim()
            : Environment.GetEnvironmentVariable("STOREMANAGEMENT_CONNECTION_STRING");
        if (e.Args is ["--prepare-store"] or ["--check-store"])
        {
            try
            {
                if (string.IsNullOrWhiteSpace(connectionString) || !File.Exists(config))
                    throw new InvalidOperationException("Missing installation configuration.");
                using var db = new StoreDbContext(new DbContextOptionsBuilder<StoreDbContext>()
                    .UseSqlServer(connectionString).Options);
                if (e.Args[0] == "--prepare-store") db.Database.Migrate();
                if (!db.Database.CanConnect() || db.Database.GetPendingMigrations().Any())
                    throw new InvalidOperationException("Database unavailable or pending migrations.");
                DeviceCheckWindow.CheckReceipt();
                Shutdown(0);
            }
            catch (Exception error)
            {
                Log.Error(error, "Installation check failed");
                Shutdown(1);
            }
            return;
        }
        if (e.Args is ["--devices"])
        {
            new DeviceCheckWindow().Show();
            return;
        }
        services.AddDbContextFactory<StoreDbContext>(options =>
            options.UseSqlServer(string.IsNullOrWhiteSpace(connectionString) ? ConnectionString : connectionString));

        // Application Services
        services.AddScoped<AuthorizationService>();
        services.AddScoped<StaffService>();
        services.AddScoped<ControlService>();
        services.AddScoped<BusinessReportService>();
        services.AddScoped<IAuthorizationService>(s => s.GetRequiredService<AuthorizationService>());
        services.AddScoped<IProductService, ProductService>();
        services.AddTransient<ICartService, CartService>();
        services.AddScoped<ISalesService, SalesService>();
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<IInventoryService, InventoryService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<SalesAnalyticsService>();
        services.AddScoped<FinancialPostingService>();
        services.AddScoped<SalesHistoryService>();

        // Desktop Services & ViewModels
        services.AddScoped<CodeGeneratorService>();
        services.AddScoped<ReceiptPrintService>();
        services.AddScoped<MainViewModel>();

        Services = services.BuildServiceProvider();

        Log.Information("StoreManagement.Desktop started.");

        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        while (true)
        {
            using var scope = Services.CreateScope();
            var auth = scope.ServiceProvider.GetRequiredService<AuthorizationService>();
            var login = new LoginWindow(auth);
            MainWindow = login;
            if (login.ShowDialog() != true) break;

            var window = new MainWindow(scope.ServiceProvider.GetRequiredService<StaffService>(),
                scope.ServiceProvider.GetRequiredService<BusinessReportService>(),scope.ServiceProvider.GetRequiredService<ControlService>())
                { DataContext = scope.ServiceProvider.GetRequiredService<MainViewModel>() };
            MainWindow = window;
            window.ShowDialog();
            auth.SignOut();
            window.DataContext = null;
            if (!window.SignOutRequested) break;
        }
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log.Information("StoreManagement.Desktop shutting down.");
        (Services as IDisposable)?.Dispose();
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}
