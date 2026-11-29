using Microsoft.EntityFrameworkCore;
using StoreManagement.Domain.Catalog;
using StoreManagement.Domain.Customers;
using StoreManagement.Domain.Inventory;
using StoreManagement.Domain.Purchasing;
using StoreManagement.Domain.Sales;

namespace StoreManagement.Infrastructure.Persistence;

public sealed class PhaseOneWorkflow(StoreDbContext db)
{
    private const short PurchaseDocumentType = 1;
    private const short SaleDocumentType = 2;

    public async Task<PurchaseReceiptResult> ReceivePurchaseAsync(
        long supplierId,
        long warehouseId,
        long productId,
        long productUnitId,
        decimal quantity,
        decimal unitCost,
        DateTime? invoiceDateUtc = null,
        CancellationToken cancellationToken = default)
    {
        var supplier = await db.Suppliers.SingleAsync(x => x.Id == supplierId, cancellationToken);
        var product = await db.Products.SingleAsync(x => x.Id == productId, cancellationToken);
        var productUnit = await db.ProductUnits
            .Include(x => x.Product)
            .Include(x => x.Unit)
            .SingleAsync(x => x.Id == productUnitId && x.ProductId == productId, cancellationToken);
        _ = await db.Warehouses.SingleAsync(x => x.Id == warehouseId, cancellationToken);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var invoice = new PurchaseInvoice(
            $"PUR-{DateTime.UtcNow:yyyyMMddHHmmssfff}",
            supplier,
            warehouseId,
            invoiceDateUtc ?? DateTime.UtcNow);
        invoice.AddLine(product, productUnit, quantity, unitCost);
        invoice.Post();
        db.PurchaseInvoices.Add(invoice);
        await db.SaveChangesAsync(cancellationToken);

        foreach (var line in invoice.Lines)
        {
            var balance = await db.StockBalances.SingleOrDefaultAsync(
                x => x.WarehouseId == warehouseId && x.ProductId == productId,
                cancellationToken);
            if (balance is null)
            {
                balance = new StockBalance(warehouseId, productId);
                db.StockBalances.Add(balance);
            }

            var before = balance.QuantityBase;
            balance.ApplyMovement(line.QuantityBase, line.UnitCost, product.AllowNegativeStock, invoice.InvoiceDateUtc);
            db.StockMovements.Add(new StockMovement(
                warehouseId,
                productId,
                StockMovementType.PurchaseReceipt,
                line.QuantityBase,
                before,
                balance.QuantityBase,
                line.UnitCost,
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
            invoice.GrandTotal,
            invoice.InvoiceDateUtc,
            invoice.DueDateUtc));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new PurchaseReceiptResult(invoice.Id, invoice.GrandTotal, quantity);
    }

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

public sealed record PurchaseReceiptResult(long InvoiceId, decimal Total, decimal QuantityReceived);

public sealed record SalePostingResult(long InvoiceId, decimal Total, decimal QuantitySoldBase, decimal PaymentAmount);
