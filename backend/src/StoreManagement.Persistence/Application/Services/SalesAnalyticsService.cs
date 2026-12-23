using StoreManagement.Persistence.Application.Interfaces;
using Microsoft.EntityFrameworkCore;
using StoreManagement.Domain.Sales;
using StoreManagement.Infrastructure.Persistence;

namespace StoreManagement.Persistence.Application.Services;

public sealed record MonthlySalesTotals(int Month, decimal Sales, decimal Returns, int InvoiceCount)
{
    public decimal NetSales => Sales - Returns;
}

public sealed record ProductSalesShare(string Sku, string Name, string Unit, decimal SoldQuantity, decimal Sales, decimal Returns, decimal SharePercent)
{
    public decimal NetSales => Sales - Returns;
}

public sealed record ReorderSuggestion(string Sku, string Name, string Unit, decimal Available, decimal ExpectedDemand, decimal ReorderLevel, decimal SuggestedQuantity);

public sealed record ReorderForecast(DateTime TargetMonth, string? Warehouse, int HistoryMonths, IReadOnlyList<ReorderSuggestion> Suggestions);

public sealed record SalesAnalyticsReport(
    IReadOnlyList<MonthlySalesTotals> Year, MonthlySalesTotals Month, IReadOnlyList<ProductSalesShare> Products, ReorderForecast Forecast);

public sealed class SalesAnalyticsService(IDbContextFactory<StoreDbContext> dbFactory, IAuthorizationService _auth)
{
    public async Task<SalesAnalyticsReport> LoadAsync(
        int year, int month, DateTime todayLocal, TimeZoneInfo timeZone, bool isArabic, CancellationToken ct = default)
    {
        _auth.EnsureRole(AppRole.Manager, nameof(LoadAsync));
        var selected = new DateTime(year, month, 1);
        var yearStart = new DateTime(year, 1, 1);
        var currentMonth = new DateTime(todayLocal.Year, todayLocal.Month, 1);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var postedSales = db.SalesInvoices.AsNoTracking()
            .Where(s => s.Status == SalesDocumentStatus.Posted || s.Status == SalesDocumentStatus.Returned);
        var postedReturns = db.SalesReturns.AsNoTracking().Where(r => r.Status == SalesDocumentStatus.Posted);

        var documents = postedSales.Select(s => new { At = s.InvoiceDateUtc, Sales = s.GrandTotal, Returns = 0m, Invoices = 1 })
            .Concat(postedReturns.Select(r => new { At = r.CreatedAtUtc, Sales = 0m, Returns = r.GrandTotal, Invoices = 0 }));
        var monthlyQueries = Enumerable.Range(1, 12).Select(number =>
        {
            var start = ToUtc(yearStart.AddMonths(number - 1), timeZone);
            var end = ToUtc(yearStart.AddMonths(number), timeZone);
            return documents.Where(d => d.At >= start && d.At < end)
                .GroupBy(_ => number)
                .Select(g => new { Month = g.Key, Sales = g.Sum(d => d.Sales), Returns = g.Sum(d => d.Returns), Invoices = g.Sum(d => d.Invoices) });
        });
        var observed = await monthlyQueries.Aggregate((earlier, later) => earlier.Concat(later))
            .ToDictionaryAsync(m => m.Month, ct);
        var annual = Enumerable.Range(1, 12)
            .Select(m => observed.TryGetValue(m, out var totals)
                ? new MonthlySalesTotals(m, totals.Sales, totals.Returns, totals.Invoices)
                : new MonthlySalesTotals(m, 0m, 0m, 0))
            .ToArray();
        var monthly = annual[month - 1];

        var selectedStart = ToUtc(selected, timeZone);
        var selectedEnd = ToUtc(selected.AddMonths(1), timeZone);
        var salesByProduct = postedSales.Where(s => s.InvoiceDateUtc >= selectedStart && s.InvoiceDateUtc < selectedEnd)
            .SelectMany(s => s.Lines.Select(l => new { l.ProductId, Quantity = l.QuantityBase, Sales = l.LineTotal, Returns = 0m }));
        var returnsByProduct = postedReturns.Where(r => r.CreatedAtUtc >= selectedStart && r.CreatedAtUtc < selectedEnd)
            .SelectMany(r => r.Lines.Select(l => new { l.ProductId, Quantity = 0m, Sales = 0m, Returns = l.LineTotal }));
        var productTotals = salesByProduct.Concat(returnsByProduct).GroupBy(l => l.ProductId)
            .Select(g => new { ProductId = g.Key, Quantity = g.Sum(l => l.Quantity), Sales = g.Sum(l => l.Sales), Returns = g.Sum(l => l.Returns) });
        var products = await (from totals in productTotals
                              join product in db.Products.AsNoTracking() on totals.ProductId equals product.Id
                              orderby totals.Sales descending, product.SKU
                              select new
                              {
                                  product.SKU,
                                  Name = isArabic ? product.NameAr ?? product.Name : product.Name,
                                  Unit = isArabic ? product.BaseUnit.NameAr ?? product.BaseUnit.Name : product.BaseUnit.Name,
                                  totals.Quantity, totals.Sales, totals.Returns
                              }).ToListAsync(ct);
        var shares = products.Select(p => new ProductSalesShare(p.SKU, p.Name, p.Unit, p.Quantity, p.Sales, p.Returns,
            monthly.Sales > 0m ? p.Sales / monthly.Sales * 100m : 0m)).ToArray();

        var forecast = await CalculateForecastAsync(db, currentMonth, timeZone, isArabic, ct);
        return new SalesAnalyticsReport(annual, monthly, shares, forecast);
    }

    private static async Task<ReorderForecast> CalculateForecastAsync(
        StoreDbContext db, DateTime currentMonth, TimeZoneInfo timeZone, bool isArabic, CancellationToken ct)
    {
        var nextMonth = currentMonth.AddMonths(1);
        var warehouse = await db.Warehouses.AsNoTracking().Where(w => w.IsDefault && w.IsActive)
            .Select(w => new { w.Id, Name = isArabic ? w.NameAr ?? w.Name : w.Name }).SingleOrDefaultAsync(ct);
        if (warehouse is null) return new ReorderForecast(nextMonth, null, 0, []);

        var end = ToUtc(currentMonth, timeZone);
        var warehouseSales = db.SalesInvoices.AsNoTracking()
            .Where(s => s.WarehouseId == warehouse.Id && s.InvoiceDateUtc < end
                && (s.Status == SalesDocumentStatus.Posted || s.Status == SalesDocumentStatus.Returned));
        var firstSale = await warehouseSales.MinAsync(s => (DateTime?)s.InvoiceDateUtc, ct);
        var historyMonths = 0;
        var demand = new Dictionary<long, decimal>();
        if (firstSale is { } observed)
        {
            var firstLocal = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(observed, DateTimeKind.Utc), timeZone);
            historyMonths = Math.Min(3, (currentMonth.Year - firstLocal.Year) * 12 + currentMonth.Month - firstLocal.Month);
            if (historyMonths > 0)
            {
                var start = ToUtc(currentMonth.AddMonths(-historyMonths), timeZone);
                var outflow = warehouseSales.Where(s => s.InvoiceDateUtc >= start)
                    .SelectMany(s => s.Lines.Select(l => new { l.ProductId, Quantity = l.QuantityBase }));
                var restocked = db.SalesReturns.AsNoTracking().Where(r => r.WarehouseId == warehouse.Id
                        && r.Status == SalesDocumentStatus.Posted && r.CreatedAtUtc >= start && r.CreatedAtUtc < end)
                    .SelectMany(r => r.Lines.Where(l => l.ReturnCondition == SalesReturnCondition.Resalable)
                        .Select(l => new { l.ProductId, Quantity = -l.QuantityBase }));
                demand = await outflow.Concat(restocked).GroupBy(l => l.ProductId)
                    .Select(g => new { ProductId = g.Key, Quantity = g.Sum(l => l.Quantity) })
                    .ToDictionaryAsync(p => p.ProductId, p => Math.Max(0m, p.Quantity) / historyMonths, ct);
            }
        }

        var stock = await (from product in db.Products.AsNoTracking()
                           where product.IsActive && product.TrackInventory
                               && product.ProductType == Domain.Catalog.ProductType.Stocked
                           join balance in db.StockBalances.AsNoTracking().Where(b => b.WarehouseId == warehouse.Id)
                               on product.Id equals balance.ProductId into balances
                           from balance in balances.DefaultIfEmpty()
                           select new
                           {
                               product.Id, product.SKU,
                               Name = isArabic ? product.NameAr ?? product.Name : product.Name,
                               Unit = isArabic ? product.BaseUnit.NameAr ?? product.BaseUnit.Name : product.BaseUnit.Name,
                               product.BaseUnit.DecimalPlaces,
                               ReorderLevel = product.ReorderLevelBaseQuantity,
                               Available = balance == null ? 0m : balance.QuantityBase - balance.ReservedBase
                           }).ToListAsync(ct);
        var suggestions = stock.Select(p =>
        {
            var forecast = demand.GetValueOrDefault(p.Id);
            var required = Math.Max(0m, Math.Max(forecast, p.ReorderLevel) - p.Available);
            var scale = p.DecimalPlaces switch { 0 => 1m, 1 => 10m, 2 => 100m, _ => 1_000m };
            return new ReorderSuggestion(p.SKU, p.Name, p.Unit, p.Available, forecast, p.ReorderLevel,
                decimal.Ceiling(required * scale) / scale);
        }).Where(p => p.SuggestedQuantity > 0m).OrderBy(p => p.Available > 0m)
            .ThenByDescending(p => p.SuggestedQuantity / Math.Max(p.SuggestedQuantity, Math.Max(p.ExpectedDemand, p.ReorderLevel)))
            .ThenBy(p => p.Sku).ToArray();
        return new ReorderForecast(nextMonth, warehouse.Name, historyMonths, suggestions);
    }

    private static DateTime ToUtc(DateTime local, TimeZoneInfo zone)
    {
        while (zone.IsInvalidTime(local)) local = local.AddMinutes(1);
        return TimeZoneInfo.ConvertTimeToUtc(local, zone);
    }

}
