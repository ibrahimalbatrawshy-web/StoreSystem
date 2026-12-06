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

        var services = new ServiceCollection();
        services.AddLogging(builder =>
        {
            builder.ClearProviders();
            builder.AddSerilog(dispose: true);
        });

        var connectionString = Environment.GetEnvironmentVariable("STOREMANAGEMENT_CONNECTION_STRING");
        services.AddDbContextFactory<StoreDbContext>(options =>
            options.UseSqlServer(string.IsNullOrWhiteSpace(connectionString) ? ConnectionString : connectionString));

        // Application Services
        services.AddSingleton<IAuthorizationService, AuthorizationService>();
        services.AddSingleton<IProductService, ProductService>();
        services.AddTransient<ICartService, CartService>();
        services.AddSingleton<ISalesService, SalesService>();
        services.AddSingleton<ICustomerService, CustomerService>();
        services.AddSingleton<IInventoryService, InventoryService>();
        services.AddSingleton<IReportService, ReportService>();
        services.AddSingleton<FinancialPostingService>();
        services.AddSingleton<SalesHistoryService>();

        // Desktop Services & ViewModels
        services.AddSingleton<CodeGeneratorService>();
        services.AddSingleton<ReceiptPrintService>();
        services.AddSingleton<MainViewModel>();

        Services = services.BuildServiceProvider();

        Log.Information("StoreManagement.Desktop started.");

        var mainWindow = new MainWindow
        {
            DataContext = Services.GetRequiredService<MainViewModel>()
        };
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log.Information("StoreManagement.Desktop shutting down.");
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}
