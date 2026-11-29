using System.Windows;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StoreManagement.Desktop.Services;
using StoreManagement.Desktop.ViewModels;
using StoreManagement.Infrastructure.Persistence;

namespace StoreManagement.Desktop;

public partial class App : Application
{
    private const string ConnectionString =
        "Server=(localdb)\\mssqllocaldb;Database=StoreManagement;Trusted_Connection=True;TrustServerCertificate=True";

    public IServiceProvider Services { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var services = new ServiceCollection();
        services.AddDbContextFactory<StoreDbContext>(options =>
            options.UseSqlServer(ConnectionString));

        services.AddSingleton<CodeGeneratorService>();
        services.AddSingleton<MainViewModel>();
        Services = services.BuildServiceProvider();

        var mainWindow = new MainWindow
        {
            DataContext = Services.GetRequiredService<MainViewModel>()
        };
        mainWindow.Show();
    }
}
