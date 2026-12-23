using System.Globalization;
using System.Windows.Input;
using StoreManagement.Desktop.Localization;
using StoreManagement.Persistence.Application.Services;

namespace StoreManagement.Desktop.ViewModels;

public sealed class SalesAnalyticsViewModel : ViewModelBase
{
    private readonly SalesAnalyticsService _service;
    private string _year = DateTime.Today.Year.ToString(CultureInfo.InvariantCulture);
    private int _selectedMonth = DateTime.Today.Month;
    private bool _isLoading;
    private string _error = string.Empty;
    private AnalyticsDisplay? _display;

    public SalesAnalyticsViewModel(SalesAnalyticsService service)
    {
        _service = service;
        RefreshCommand = new AsyncRelayCommand(LoadAsync, () => !IsLoading);
    }

    public string Year { get => _year; set => SetProperty(ref _year, value); }
    public int SelectedMonth { get => _selectedMonth; set => SetProperty(ref _selectedMonth, value); }
    public IReadOnlyList<AnalyticsMonthOption> Months => Enumerable.Range(1, 12)
        .Select(month => new AnalyticsMonthOption(month, DisplayCulture.DateTimeFormat.GetMonthName(month))).ToArray();
    public bool IsLoading { get => _isLoading; private set => SetProperty(ref _isLoading, value); }
    public string Error { get => _error; private set => SetProperty(ref _error, value); }
    public AnalyticsDisplay? Display { get => _display; private set => SetProperty(ref _display, value); }
    public ICommand RefreshCommand { get; }

    public async Task LoadAsync()
    {
        if (IsLoading) return;
        var today = DateTime.Today;
        if (!int.TryParse(Year, NumberStyles.None, CultureInfo.InvariantCulture, out var year)
            || year < 1900 || year > today.Year || SelectedMonth is < 1 or > 12)
        {
            Error = Loc.Instance["AnalyticsInvalidPeriod"];
            return;
        }

        var month = SelectedMonth;
        OnPropertyChanged(nameof(Months));
        SelectedMonth = month;
        Error = string.Empty;
        IsLoading = true;
        try
        {
            var report = await _service.LoadAsync(year, month, today, TimeZoneInfo.Local, Loc.Instance.IsArabic);
            var culture = DisplayCulture;
            var maxSales = report.Year.Max(m => m.Sales);
            var annual = report.Year.Select(m => new AnalyticsYearRow(
                culture.DateTimeFormat.GetMonthName(m.Month),
                year == today.Year && m.Month > today.Month,
                m, maxSales > 0m ? m.Sales / maxSales * 100m : 0m)).ToArray();
            Display = new AnalyticsDisplay(
                new DateTime(year, month, 1).ToString("MMMM yyyy", culture),
                year, report.Month, report.Products, annual,
                report.Year.Sum(m => m.NetSales), report.Forecast.Suggestions,
                report.Forecast.TargetMonth.ToString("MMMM yyyy", culture),
                report.Forecast.Warehouse ?? Loc.Instance["AnalyticsNoWarehouse"],
                report.Forecast.HistoryMonths);
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "Error loading sales analytics for {Year}/{Month}", year, month);
            Error = Loc.Instance["AnalyticsLoadError"];
        }
        finally
        {
            IsLoading = false;
        }
    }

    private static CultureInfo DisplayCulture => CultureInfo.GetCultureInfo(Loc.Instance.IsArabic ? "ar-EG" : "en-US");
}

public sealed record AnalyticsMonthOption(int Number, string Name);
public sealed record AnalyticsYearRow(string Month, bool IsFuture, MonthlySalesTotals Totals, decimal BarPercent);
public sealed record AnalyticsDisplay(string Period, int Year, MonthlySalesTotals Month, IReadOnlyList<ProductSalesShare> Products,
    IReadOnlyList<AnalyticsYearRow> Annual, decimal YearNetSales, IReadOnlyList<ReorderSuggestion> Suggestions,
    string TargetMonth, string Warehouse, int HistoryMonths);
