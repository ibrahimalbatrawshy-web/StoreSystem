using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using StoreManagement.Domain.Cash;
using StoreManagement.Domain.Purchasing;
using StoreManagement.Domain.Sales;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Application.DTOs;
using StoreManagement.Persistence.Application.Interfaces;
using StoreManagement.Persistence.Common;

namespace StoreManagement.Persistence.Application.Services;

public sealed class ReportService : IReportService
{
    private readonly IAuthorizationService _auth;
    private readonly IDbContextFactory<StoreDbContext> _dbFactory;
    private readonly ILogger<ReportService> _logger;

    public ReportService(IDbContextFactory<StoreDbContext> dbFactory, ILogger<ReportService> logger, IAuthorizationService auth)
    {
        _auth = auth;
        _dbFactory = dbFactory;
        _logger = logger;
    }

    public async Task<Result<DailyReportDto>> GetDailyReportAsync(DateTime localDate)
    {
        _auth.EnsureRole(AppRole.Manager, nameof(GetDailyReportAsync));
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();

            var startUtc = localDate.Date.ToUniversalTime();
            var endUtc = localDate.Date.AddDays(1).ToUniversalTime();

            var sales = await db.SalesInvoices
                .AsNoTracking()
                .Where(s => s.InvoiceDateUtc >= startUtc && s.InvoiceDateUtc < endUtc
                    && (s.Status == SalesDocumentStatus.Posted || s.Status == SalesDocumentStatus.Returned))
                .Select(s => s.GrandTotal)
                .ToListAsync();

            // PaidTotal changes with later collections. Keep the original sale mix stable.
            var totalSales = sales.Sum();
            var payments = await db.SalesPayments.AsNoTracking()
                .Where(p => p.Status == PaymentStatus.Completed
                    && p.SalesInvoice.InvoiceDateUtc >= startUtc && p.SalesInvoice.InvoiceDateUtc < endUtc
                    && (p.SalesInvoice.Status == SalesDocumentStatus.Posted || p.SalesInvoice.Status == SalesDocumentStatus.Returned))
                .GroupBy(p => p.PaymentMethod.MethodType)
                .Select(g => new { Method = g.Key, Amount = g.Sum(p => p.Amount) })
                .ToListAsync();
            var cashSales = payments.Where(p => p.Method == PaymentMethodType.Cash).Sum(p => p.Amount);
            var creditSales = totalSales - payments.Where(p => p.Method != PaymentMethodType.CustomerCredit).Sum(p => p.Amount);
            var totalReturns = await db.SalesReturns.AsNoTracking()
                .Where(r => r.Status == SalesDocumentStatus.Posted && r.CreatedAtUtc >= startUtc && r.CreatedAtUtc < endUtc)
                .SumAsync(r => (decimal?)r.GrandTotal) ?? 0m;
            var netCashFlow = await db.CashTransactions.AsNoTracking()
                .Where(t => t.TransactionType != CashTransactionType.Opening
                    && t.TransactionDateUtc >= startUtc && t.TransactionDateUtc < endUtc)
                .SumAsync(t => (decimal?)(t.Direction == CashDirection.In ? t.Amount : -t.Amount)) ?? 0m;

            var totalExpenses = await db.Expenses
                .AsNoTracking()
                .Where(e => e.Status == ExpenseStatus.Posted && e.ExpenseDateUtc >= startUtc && e.ExpenseDateUtc < endUtc)
                .SumAsync(e => (decimal?)e.Amount) ?? 0m;

            var customerBalances = await db.Customers.AsNoTracking().Where(c => !c.IsWalkIn)
                .Select(c => c.OpeningBalance + (db.CustomerTransactions.Where(t => t.CustomerId == c.Id)
                    .Sum(t => (decimal?)(t.Debit - t.Credit)) ?? 0m))
                .ToListAsync();
            var openReceivables = customerBalances.Where(balance => balance > 0m).Sum();

            var openPayables = await db.PurchaseInvoices
                .AsNoTracking()
                .Where(p => p.Status == PurchaseDocumentStatus.Posted && p.GrandTotal > p.PaidTotal)
                .SumAsync(p => (decimal?)(p.GrandTotal - p.PaidTotal)) ?? 0m;

            return Result.Success(new DailyReportDto(
                localDate.Date,
                totalSales,
                sales.Count,
                cashSales,
                creditSales,
                totalExpenses,
                netCashFlow,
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
