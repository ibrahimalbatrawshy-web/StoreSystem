using Microsoft.EntityFrameworkCore;
using StoreManagement.Infrastructure.Persistence;

namespace StoreManagement.Desktop.Services;

/// <summary>
/// Generates sequential business codes like CUS-001, SUP-001, INV-2026-0001.
/// Handles existing codes with or without hyphen (e.g. CUS001 / CUS-001).
/// </summary>
public sealed class CodeGeneratorService
{
    private readonly IDbContextFactory<StoreDbContext> _dbFactory;

    public CodeGeneratorService(IDbContextFactory<StoreDbContext> dbFactory)
        => _dbFactory = dbFactory;

    public async Task<string> NextCustomerCodeAsync()
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var codes = await db.Customers
            .AsNoTracking()
            .Where(c => c.CustomerCode.StartsWith("CUS"))
            .Select(c => c.CustomerCode)
            .ToListAsync();

        return BuildNext("CUS", codes, 3);
    }

    public async Task<string> NextSupplierCodeAsync()
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var codes = await db.Suppliers
            .AsNoTracking()
            .Where(s => s.SupplierCode.StartsWith("SUP"))
            .Select(s => s.SupplierCode)
            .ToListAsync();

        return BuildNext("SUP", codes, 3);
    }

    public async Task<string> NextPurchaseInvoiceNumberAsync()
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var prefix = $"PINV-{DateTime.Now.Year}";
        var codes = await db.PurchaseInvoices
            .AsNoTracking()
            .Where(p => p.InvoiceNumber.StartsWith(prefix))
            .Select(p => p.InvoiceNumber)
            .ToListAsync();

        return BuildNext(prefix, codes, 4);
    }

    public async Task<string> NextSalesInvoiceNumberAsync()
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var prefix = $"SINV-{DateTime.Now.Year}";
        var codes = await db.SalesInvoices
            .AsNoTracking()
            .Where(s => s.InvoiceNumber.StartsWith(prefix))
            .Select(s => s.InvoiceNumber)
            .ToListAsync();

        return BuildNext(prefix, codes, 4);
    }

    public async Task<string> NextCustomerPaymentNumberAsync()
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var prefix = $"RCP-{DateTime.Now.Year}";
        var codes = await db.CustomerPayments
            .AsNoTracking()
            .Where(p => p.PaymentNumber != null && p.PaymentNumber.StartsWith(prefix))
            .Select(p => p.PaymentNumber!)
            .ToListAsync();

        return BuildNext(prefix, codes, 4);
    }

    public async Task<string> NextSupplierPaymentNumberAsync()
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var prefix = $"PAY-{DateTime.Now.Year}";
        var codes = await db.SupplierPayments
            .AsNoTracking()
            .Where(p => p.PaymentNumber != null && p.PaymentNumber.StartsWith(prefix))
            .Select(p => p.PaymentNumber!)
            .ToListAsync();

        return BuildNext(prefix, codes, 4);
    }

    public async Task<string> NextExpenseNumberAsync()
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var prefix = $"EXP-{DateTime.Now.Year}";
        var codes = await db.Expenses
            .AsNoTracking()
            .Where(e => e.ExpenseNumber != null && e.ExpenseNumber.StartsWith(prefix))
            .Select(e => e.ExpenseNumber!)
            .ToListAsync();

        return BuildNext(prefix, codes, 4);
    }

    public async Task<string> NextProductSkuAsync()
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var codes = await db.Products
            .AsNoTracking()
            .Where(p => p.SKU.StartsWith("EG"))
            .Select(p => p.SKU)
            .ToListAsync();

        return BuildNext("EG", codes, 4);
    }

    private static string BuildNext(string prefix, IEnumerable<string> existingCodes, int digits)
    {
        var max = 0;
        foreach (var code in existingCodes)
        {
            if (string.IsNullOrWhiteSpace(code)) continue;
            var tail = code.AsSpan(prefix.Length).TrimStart('-');
            if (int.TryParse(tail, out var num) && num > max)
                max = num;
        }

        return $"{prefix}-{(max + 1).ToString($"D{digits}")}";
    }
}
