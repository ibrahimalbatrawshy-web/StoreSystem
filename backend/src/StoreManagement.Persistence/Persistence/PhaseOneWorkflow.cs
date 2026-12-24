using System.Data;
using Microsoft.EntityFrameworkCore;
using StoreManagement.Domain.Catalog;
using StoreManagement.Domain.Customers;
using StoreManagement.Domain.Inventory;
using StoreManagement.Domain.Purchasing;
using StoreManagement.Domain.Sales;
using StoreManagement.Domain.Cash;
using StoreManagement.Persistence.Application.Services;

namespace StoreManagement.Infrastructure.Persistence;

public sealed class PhaseOneWorkflow(StoreDbContext db, long? actorId = null)
{
    private const short PurchaseDocumentType = 1;
    private const short SaleDocumentType = 2;

    public Task<PurchaseReceiptResult> ReceivePurchaseAsync(
        long supplierId,
        long warehouseId,
        long productId,
        long productUnitId,
        decimal quantity,
        decimal unitCost,
        DateTime? invoiceDateUtc = null,
        CancellationToken cancellationToken = default) =>
        ReceivePurchaseAsync(supplierId, warehouseId, [new(productId, productUnitId, quantity, unitCost)],
            Guid.NewGuid(), invoiceDateUtc, cancellationToken);

    public async Task<PurchaseReceiptResult> ReceivePurchaseAsync(
        long supplierId,
        long warehouseId,
        IReadOnlyList<PurchaseReceiptLine> lines,
        Guid operationId,
        DateTime? invoiceDateUtc = null,
        CancellationToken cancellationToken = default,
        decimal cashPaid = 0m)
    {
        if (cashPaid < 0m || decimal.Round(cashPaid, 2) != cashPaid)
            throw new ArgumentOutOfRangeException(nameof(cashPaid));
        var paymentNo = $"POS-{operationId:N}";
        if (operationId == Guid.Empty) throw new ArgumentException("A receipt operation ID is required.", nameof(operationId));
        var requested = lines.ToArray();
        if (requested.Length == 0 || requested.Any(l => !l.HasValidAmounts))
            throw new ArgumentException("Enter at least one line with a positive quantity and a valid unit cost.", nameof(lines));

        var number = $"PUR-{operationId:N}";
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var existing = await db.PurchaseInvoices.AsNoTracking().Include(i => i.Lines).ThenInclude(l => l.ProductUnit)
            .SingleOrDefaultAsync(i => i.InvoiceNumber == number, cancellationToken);
        if (existing is not null)
        {
            var postedLines = existing.Lines
                .Select(l => new PurchaseReceiptLine(l.ProductId, l.ProductUnitId, l.Quantity, l.UnitCost,
                    l.ProductUnit.IsBaseUnit ? (int)l.ConversionToBaseSnapshot : 1, l.BatchNumber, l.ExpiryDate));
            var initialPaid = await db.SupplierPayments.Where(p => p.PaymentNumber == paymentNo)
                .Select(p => p.Amount).SingleOrDefaultAsync(cancellationToken);
            if (initialPaid != cashPaid || existing.SupplierId != supplierId || existing.WarehouseId != warehouseId
                || existing.Status != PurchaseDocumentStatus.Posted
                || (invoiceDateUtc.HasValue && existing.InvoiceDateUtc != invoiceDateUtc.Value)
                || !OrderForComparison(postedLines).SequenceEqual(OrderForComparison(requested)))
                throw new InvalidOperationException("This receipt ID belongs to a different invoice.");
            return ToReceipt(existing);
        }

        var supplier = await db.Suppliers.SingleOrDefaultAsync(x => x.Id == supplierId && x.IsActive, cancellationToken)
            ?? throw new InvalidOperationException("Select an active supplier.");
        if (!await db.Warehouses.AnyAsync(x => x.Id == warehouseId && x.IsActive, cancellationToken))
            throw new InvalidOperationException("Select an active warehouse.");

        var unitIds = requested.Select(l => l.ProductUnitId).Distinct().ToArray();
        var units = await db.ProductUnits.Include(u => u.Product).Include(u => u.Unit)
            .Where(u => unitIds.Contains(u.Id) && u.IsActive && u.IsPurchaseUnit && u.Product.IsActive && u.Unit.IsActive)
            .ToDictionaryAsync(u => u.Id, cancellationToken);
        var invoice = new PurchaseInvoice(
            number,
            supplier,
            warehouseId,
            invoiceDateUtc ?? DateTime.UtcNow);
        foreach (var line in requested)
        {
            if (!units.TryGetValue(line.ProductUnitId, out var unit) || unit.ProductId != line.ProductId)
                throw new InvalidOperationException("A line contains an unavailable purchase unit.");
            if (decimal.Round(line.Quantity,Math.Min(3,(int)unit.Unit.DecimalPlaces))!=line.Quantity) throw new InvalidOperationException("Invalid unit precision.");
            if (line.Pack > 1 && (!unit.IsBaseUnit || unit.Unit.Code != "PCS") || line.Expiry?.Date < DateTime.Today)
                throw new InvalidOperationException("Invalid packaging or expired batch.");
            var quantityBase = line.Quantity * unit.ConversionToBase * line.Pack;
            if (decimal.Round(quantityBase, 3) != quantityBase || quantityBase is <= 0m or >= 1_000_000_000_000_000m)
                throw new InvalidOperationException("A line cannot be represented in the base unit to three decimal places.");
            invoice.AddLine(unit.Product, unit, line.Quantity, line.UnitCost,
                batchNumber: line.Batch, expiryDate: line.Expiry, pack: line.Pack);
        }

        invoice.Post();
        if (cashPaid > invoice.GrandTotal) throw new ArgumentOutOfRangeException(nameof(cashPaid));
        if (invoice.GrandTotal > PurchaseReceiptLine.MaxAmount)
            throw new InvalidOperationException("The invoice total is outside the supported amount range.");
        db.PurchaseInvoices.Add(invoice);
        if (actorId.HasValue)
        {
            db.Entry(invoice).Property(i => i.CreatedByUserId).CurrentValue = actorId;
            db.AuditEntries.Add(new Domain.Audit.AuditEntry("Desktop", "Purchase", invoice.InvoiceNumber, actorId));
        }

        var productIds = requested.Select(l => l.ProductId).Distinct().ToArray();
        var balances = await db.StockBalances.Where(b => b.WarehouseId == warehouseId && productIds.Contains(b.ProductId))
            .ToDictionaryAsync(b => b.ProductId, cancellationToken);
        var supplierBalance = await GetSupplierBalanceAsync(db, supplierId, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        foreach (var line in invoice.Lines)
        {
            if (!balances.TryGetValue(line.ProductId, out var balance))
            {
                balance = new StockBalance(warehouseId, line.ProductId);
                balances.Add(line.ProductId, balance);
                db.StockBalances.Add(balance);
            }

            var before = balance.QuantityBase;
            var costPerBaseUnit = line.UnitCost / line.ConversionToBaseSnapshot;
            balance.ApplyMovement(line.QuantityBase, costPerBaseUnit, line.Product.AllowNegativeStock, invoice.InvoiceDateUtc);
            db.StockMovements.Add(new StockMovement(
                warehouseId,
                line.ProductId,
                StockMovementType.PurchaseReceipt,
                line.QuantityBase,
                before,
                balance.QuantityBase,
                costPerBaseUnit,
                invoice.Id,
                line.Id));
        }

        db.SupplierTransactions.Add(new SupplierTransaction(
            supplier.Id,
            SupplierTransactionType.Purchase,
            PurchaseDocumentType,
            invoice.Id,
            invoice.GrandTotal,
            0,
            supplierBalance + invoice.GrandTotal,
            invoice.InvoiceDateUtc,
            invoice.DueDateUtc));
        if (cashPaid > 0m)
        {
            var shift = await CashDrawer.OpenSessions(db).SingleOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException("ReceiptShift");
            var net = await CashDrawer.ShiftMovements(db, shift.Id)
                .SumAsync(t => t.Direction == CashDirection.In ? t.Amount : -t.Amount, cancellationToken);
            if (shift.OpeningBalance + net < cashPaid) throw new InvalidOperationException("ReceiptCash");
            var method = await db.PaymentMethods.Where(m => m.IsActive && m.MethodType == PaymentMethodType.Cash && m.AffectsCashDrawer)
                .OrderBy(m => m.Id).FirstAsync(cancellationToken);
            var now = DateTime.UtcNow;
            var payment = new SupplierPayment(paymentNo, supplier.Id, method, cashPaid, now, shift.Id);
            payment.Allocate(invoice.Id, cashPaid);
            invoice.RegisterPayment(cashPaid);
            db.SupplierPayments.Add(payment);
            await db.SaveChangesAsync(cancellationToken);
            db.SupplierTransactions.Add(new SupplierTransaction(supplier.Id, SupplierTransactionType.Payment,
                2, payment.Id, cashPaid, 0m, supplierBalance + invoice.GrandTotal - cashPaid, now));
            db.CashTransactions.Add(new CashTransaction(shift.Id, CashTransactionType.SupplierPayment, CashDirection.Out,
                cashPaid, now, (short)CashTransactionType.SupplierPayment, payment.Id, paymentNo));
            if (actorId.HasValue)
                db.AuditEntries.Add(new Domain.Audit.AuditEntry("Desktop", "SupplierPayment", paymentNo, actorId));
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return ToReceipt(invoice);
    }

    private static PurchaseReceiptResult ToReceipt(PurchaseInvoice invoice) =>
        new(invoice.Id, invoice.GrandTotal, invoice.Lines.Sum(l => l.Quantity)) { InvoiceNumber = invoice.InvoiceNumber };

    private static IOrderedEnumerable<PurchaseReceiptLine> OrderForComparison(IEnumerable<PurchaseReceiptLine> lines) =>
        lines.OrderBy(l => l.ProductUnitId).ThenBy(l => l.ProductId).ThenBy(l => l.Quantity).ThenBy(l => l.UnitCost)
            .ThenBy(l => l.Pack).ThenBy(l => l.Batch).ThenBy(l => l.Expiry);

    internal static async Task<decimal> GetSupplierBalanceAsync(StoreDbContext db, long supplierId, CancellationToken ct) =>
        // Historical purchase receipts stored the liability on the debit side.
        await db.SupplierTransactions.Where(t => t.SupplierId == supplierId)
            .SumAsync(t => (decimal?)(t.TransactionType == SupplierTransactionType.Purchase
                ? t.Debit + t.Credit
                : t.TransactionType == SupplierTransactionType.Payment ? -(t.Debit + t.Credit) : t.Credit - t.Debit), ct) ?? 0m;

    public async Task<SalePostingResult> PostSaleAsync(
        long warehouseId,
        long productId,
        long productUnitId,
        long priceTypeId,
        decimal quantity,
        decimal unitPrice,
        long paymentMethodId,
        decimal paymentAmount,
        long? customerId = null,
        DateTime? invoiceDateUtc = null,
        CancellationToken cancellationToken = default)
    {
        var product = await db.Products.SingleAsync(x => x.Id == productId, cancellationToken);
        var productUnit = await db.ProductUnits
            .Include(x => x.Product)
            .Include(x => x.Unit)
            .SingleAsync(x => x.Id == productUnitId && x.ProductId == productId, cancellationToken);
        var priceType = await db.PriceTypes.SingleAsync(x => x.Id == priceTypeId, cancellationToken);
        var paymentMethod = await db.PaymentMethods.SingleAsync(x => x.Id == paymentMethodId, cancellationToken);
        _ = await db.Warehouses.SingleAsync(x => x.Id == warehouseId, cancellationToken);
        if (customerId.HasValue)
        {
            _ = await db.Customers.SingleAsync(x => x.Id == customerId.Value, cancellationToken);
        }

        var balance = await db.StockBalances.SingleOrDefaultAsync(
            x => x.WarehouseId == warehouseId && x.ProductId == productId,
            cancellationToken) ?? throw new InvalidOperationException("The product has no stock balance.");
        if (balance.AvailableBase < productUnit.ToBaseQuantity(quantity) && !product.AllowNegativeStock)
        {
            throw new InvalidOperationException("Insufficient stock.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var invoice = new SalesInvoice(
            $"SAL-{DateTime.UtcNow:yyyyMMddHHmmssfff}",
            warehouseId,
            priceType,
            invoiceDateUtc ?? DateTime.UtcNow,
            customerId);
        var line = invoice.AddLine(product, productUnit, quantity, unitPrice, costAtSale: balance.AverageCostBase);
        invoice.Post();
        invoice.AddPayment(paymentAmount);
        db.SalesInvoices.Add(invoice);
        await db.SaveChangesAsync(cancellationToken);

        var before = balance.QuantityBase;
        var expired = await LotService.ExpiredAsync(db, warehouseId, productId);
        if (expired > 0 && line.QuantityBase > balance.AvailableBase - expired)
            throw new InvalidOperationException("Insufficient non-expired stock.");
        balance.ApplyMovement(-line.QuantityBase, balance.AverageCostBase, product.AllowNegativeStock, invoice.InvoiceDateUtc);
        db.StockMovements.Add(new StockMovement(
            warehouseId,
            productId,
            StockMovementType.Sale,
            -line.QuantityBase,
            before,
            balance.QuantityBase,
            line.CostAtSale,
            invoice.Id,
            line.Id));
        db.SalesPayments.Add(new SalesPayment(invoice, paymentMethod, paymentAmount, invoice.InvoiceDateUtc));

        if (customerId.HasValue)
        {
            db.CustomerTransactions.Add(new CustomerTransaction(
                customerId.Value,
                CustomerTransactionType.Sale,
                SaleDocumentType,
                invoice.Id,
                invoice.GrandTotal,
                0,
                invoice.GrandTotal,
                invoice.InvoiceDateUtc));
            if (paymentAmount > 0)
            {
                db.CustomerTransactions.Add(new CustomerTransaction(
                    customerId.Value,
                    CustomerTransactionType.Payment,
                    SaleDocumentType,
                    invoice.Id,
                    0,
                    paymentAmount,
                    invoice.GrandTotal - paymentAmount,
                    invoice.InvoiceDateUtc));
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new SalePostingResult(invoice.Id, invoice.GrandTotal, line.QuantityBase, paymentAmount);
    }
}

public sealed record PurchaseReceiptLine(long ProductId, long ProductUnitId, decimal Quantity, decimal UnitCost,
    int Pack = 1, string? Batch = null, DateTime? Expiry = null)
{
    public const decimal MaxAmount = 9_999_999_999_999_999.99m;

    public bool HasValidAmounts => Quantity is > 0m and < 1_000_000_000_000_000m && decimal.Round(Quantity, 3) == Quantity
        && UnitCost is >= 0m and < 100_000_000_000_000m && decimal.Round(UnitCost, 4) == UnitCost
        && Pack is >= 1 and <= 10000 && (Pack == 1 || Quantity == decimal.Truncate(Quantity))
        && Batch?.Length is not > 50 && Batch?.Any(char.IsControl) != true
        && (Expiry == null || Expiry == Expiry.Value.Date)
        && (UnitCost == 0m || Quantity <= MaxAmount / UnitCost);
}

public sealed record PurchaseReceiptResult(long InvoiceId, decimal Total, decimal QuantityReceived)
{
    public string InvoiceNumber { get; init; } = string.Empty;
}

public sealed record SalePostingResult(long InvoiceId, decimal Total, decimal QuantitySoldBase, decimal PaymentAmount);
