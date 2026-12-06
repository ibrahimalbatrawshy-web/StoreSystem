using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StoreManagement.Domain.Cash;
using StoreManagement.Domain.Sales;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Application.DTOs;
using StoreManagement.Persistence.Application.Interfaces;
using StoreManagement.Persistence.Common;

namespace StoreManagement.Persistence.Application.Services;

public sealed class ReportService : IReportService
{
    private readonly IDbContextFactory<StoreDbContext> _dbFactory;
    private readonly ILogger<ReportService> _logger;

    public ReportService(IDbContextFactory<StoreDbContext> dbFactory, ILogger<ReportService> logger)
    {
        _dbFactory = dbFactory;
        _logger = logger;
    }

    public async Task<Result<DailyReportDto>> GetDailyReportAsync(DateTime localDate)
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();

            var startUtc = localDate.Date.ToUniversalTime();
            var endUtc = localDate.Date.AddDays(1).ToUniversalTime();

            var sales = await db.SalesInvoices
                .AsNoTracking()
                .Where(s => s.InvoiceDateUtc >= startUtc && s.InvoiceDateUtc < endUtc
                    && (s.Status == SalesDocumentStatus.Posted || s.Status == SalesDocumentStatus.Returned))
                .Select(s => new { s.GrandTotal, s.PaidTotal })
                .ToListAsync();

            var totalSales = sales.Sum(s => s.GrandTotal);
            var cashSales = sales.Sum(s => s.PaidTotal);
            var creditSales = totalSales - cashSales;
            var totalReturns = await db.SalesReturns.AsNoTracking()
                .Where(r => r.Status == SalesDocumentStatus.Posted && r.CreatedAtUtc >= startUtc && r.CreatedAtUtc < endUtc)
                .SumAsync(r => (decimal?)r.GrandTotal) ?? 0m;
            var cashRefunds = await db.CashTransactions.AsNoTracking()
                .Where(t => t.ReferenceType == SalesHistoryService.CashReturnReferenceType && t.Direction == CashDirection.Out
                    && t.TransactionDateUtc >= startUtc && t.TransactionDateUtc < endUtc)
                .SumAsync(t => (decimal?)t.Amount) ?? 0m;

            var totalExpenses = await db.Expenses
                .AsNoTracking()
                .Where(e => e.Status == ExpenseStatus.Posted && e.ExpenseDateUtc >= startUtc && e.ExpenseDateUtc < endUtc)
                .SumAsync(e => (decimal?)e.Amount) ?? 0m;

            var openReceivables = await db.SalesInvoices
                .AsNoTracking()
                .Where(s => s.Status == SalesDocumentStatus.Posted && s.GrandTotal > s.PaidTotal)
                .SumAsync(s => (decimal?)(s.GrandTotal - s.PaidTotal)) ?? 0m;

            var openPayables = await db.PurchaseInvoices
                .AsNoTracking()
                .Where(p => p.GrandTotal > p.PaidTotal)
                .SumAsync(p => (decimal?)(p.GrandTotal - p.PaidTotal)) ?? 0m;

            return Result.Success(new DailyReportDto(
                localDate.Date,
                totalSales,
                sales.Count,
                cashSales,
                creditSales,
                totalExpenses,
                cashSales - totalExpenses - cashRefunds,
                openReceivables,
                openPayables,
                totalReturns));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating daily report for {Date}", localDate);
            return Result.Failure<DailyReportDto>(ex.Message);
        }
    }
}
