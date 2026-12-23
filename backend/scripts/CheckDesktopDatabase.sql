-- Read-only reconciliation for the desktop store. Run between shifts.
-- Status 2 = posted documents, 5 = returned sales, 1 = completed payments.
SET NOCOUNT ON;
SELECT DB_NAME() AS DatabaseName, COUNT(*) AS Migrations, MAX(MigrationId) AS LatestMigration
FROM dbo.__EFMigrationsHistory;

SELECT 'Default warehouse' AS CheckName, ABS(COUNT(*)-1) AS Issues FROM Inventory.Warehouses WHERE IsDefault=1 AND IsActive=1
UNION ALL SELECT 'Default register', ABS(COUNT(*)-1) FROM Cash.CashRegisters WHERE IsDefault=1 AND IsActive=1
UNION ALL SELECT 'Untrusted foreign keys', COUNT(*) FROM sys.foreign_keys WHERE is_disabled=1 OR is_not_trusted=1
UNION ALL SELECT 'Multiple open shifts', COUNT(*) FROM (SELECT CashRegisterId FROM Cash.CashSessions WHERE Status=1 GROUP BY CashRegisterId HAVING COUNT(*)>1) x
UNION ALL SELECT 'Closed drawer totals', COUNT(*) FROM Cash.CashSessions s
OUTER APPLY (SELECT SUM(CASE WHEN Direction=1 THEN Amount ELSE -Amount END) AS Net FROM Cash.CashTransactions WHERE CashSessionId=s.Id AND TransactionType<>1) t
WHERE s.Status=2 AND (s.ExpectedClosingBalance IS NULL OR s.ExpectedClosingBalance<>s.OpeningBalance+COALESCE(t.Net,0)
OR s.ClosingBalance IS NULL OR s.ClosingVariance IS NULL OR s.ClosingBalance-s.ExpectedClosingBalance<>s.ClosingVariance)
UNION ALL SELECT 'Stock movement arithmetic', COUNT(*) FROM Inventory.StockMovements WHERE QuantityBeforeBase+QuantityBase<>QuantityAfterBase
UNION ALL SELECT 'Stock movement continuity', COUNT(*) FROM (
SELECT QuantityBeforeBase,LAG(QuantityAfterBase) OVER(PARTITION BY WarehouseId,ProductId ORDER BY Id) AS PreviousQuantity FROM Inventory.StockMovements
) m WHERE PreviousQuantity<>QuantityBeforeBase
UNION ALL SELECT 'Final stock balances', COUNT(*) FROM Inventory.StockBalances b FULL JOIN (
SELECT WarehouseId,ProductId,QuantityAfterBase FROM (
SELECT *,ROW_NUMBER() OVER(PARTITION BY WarehouseId,ProductId ORDER BY Id DESC) AS rn FROM Inventory.StockMovements
) m WHERE rn=1) l ON b.ProductId=l.ProductId AND b.WarehouseId=l.WarehouseId
WHERE b.ProductId IS NULL OR b.QuantityBase<>COALESCE(l.QuantityAfterBase,0)
UNION ALL SELECT 'Negative available stock', COUNT(*) FROM Inventory.StockBalances b JOIN Catalog.Products p ON b.ProductId=p.Id
WHERE b.QuantityBase<b.ReservedBase AND p.AllowNegativeStock=0
UNION ALL SELECT 'Sale totals', COUNT(*) FROM Sales.SalesInvoices i
OUTER APPLY (SELECT SUM(LineTotal) AS Total FROM Sales.SalesInvoiceLines WHERE SalesInvoiceId=i.Id) l
WHERE i.Status IN (2,5) AND (l.Total IS NULL OR l.Total<>i.GrandTotal OR i.PaidTotal>i.GrandTotal)
UNION ALL SELECT 'Sales payments and allocations', COUNT(*) FROM Sales.SalesInvoices i
OUTER APPLY (SELECT SUM(Amount) AS Paid FROM Sales.SalesPayments WHERE SalesInvoiceId=i.Id AND Status=1) p
OUTER APPLY (SELECT SUM(AllocatedAmount) AS Paid FROM Customers.PaymentAllocations WHERE SalesInvoiceId=i.Id) a
WHERE i.Status IN (2,5) AND i.PaidTotal<>COALESCE(p.Paid,0)+COALESCE(a.Paid,0)
UNION ALL SELECT 'Purchase totals', COUNT(*) FROM Purchasing.PurchaseInvoices i
OUTER APPLY (SELECT SUM(LineTotal) AS Total FROM Purchasing.PurchaseInvoiceLines WHERE PurchaseInvoiceId=i.Id) l
WHERE i.Status=2 AND (l.Total IS NULL OR l.Total<>i.GrandTotal OR i.PaidTotal>i.GrandTotal)
UNION ALL SELECT 'Supplier allocations', COUNT(*) FROM Purchasing.PurchaseInvoices i
OUTER APPLY (SELECT SUM(AllocatedAmount) AS Paid FROM Purchasing.SupplierPaymentAllocations WHERE PurchaseInvoiceId=i.Id) a
WHERE i.Status=2 AND i.PaidTotal<>COALESCE(a.Paid,0)
UNION ALL SELECT 'Return totals', COUNT(*) FROM Sales.SalesReturns r
OUTER APPLY (SELECT SUM(LineTotal) AS Total FROM Sales.SalesReturnLines WHERE SalesReturnId=r.Id) l
WHERE r.Status=2 AND (l.Total IS NULL OR l.Total<>r.GrandTotal)
UNION ALL SELECT 'Returns exceeding sold quantities', COUNT(*) FROM (
SELECT r.OriginalSalesInvoiceId,l.ProductUnitId,SUM(l.Quantity) AS Qty FROM Sales.SalesReturns r JOIN Sales.SalesReturnLines l ON r.Id=l.SalesReturnId
WHERE r.Status=2 GROUP BY r.OriginalSalesInvoiceId,l.ProductUnitId) ret
OUTER APPLY (SELECT SUM(Quantity) AS Qty FROM Sales.SalesInvoiceLines WHERE SalesInvoiceId=ret.OriginalSalesInvoiceId AND ProductUnitId=ret.ProductUnitId) sold
WHERE ret.Qty>COALESCE(sold.Qty,0)
UNION ALL SELECT 'Customer ledger versus unpaid invoices', COUNT(*) FROM Customers.Customers c
OUTER APPLY (SELECT SUM(Debit-Credit) AS Due FROM Customers.CustomerTransactions WHERE CustomerId=c.Id) t
OUTER APPLY (SELECT SUM(GrandTotal-PaidTotal) AS Due FROM Sales.SalesInvoices WHERE CustomerId=c.Id AND Status=2) i
WHERE COALESCE(t.Due,0)<>COALESCE(i.Due,0)
UNION ALL SELECT 'Supplier ledger versus unpaid invoices', COUNT(*) FROM Purchasing.Suppliers s
OUTER APPLY (SELECT SUM(CASE TransactionType WHEN 1 THEN Debit+Credit WHEN 2 THEN -Debit-Credit ELSE Credit-Debit END) AS Due FROM Purchasing.SupplierTransactions WHERE SupplierId=s.Id) t
OUTER APPLY (SELECT SUM(GrandTotal-PaidTotal) AS Due FROM Purchasing.PurchaseInvoices WHERE SupplierId=s.Id AND Status=2) i
WHERE COALESCE(t.Due,0)<>COALESCE(i.Due,0);

-- Opening balances and unapplied payments can explain ledger differences.
SELECT COUNT(*) AS ActiveProducts,
SUM(CASE WHEN b.QuantityBase IS NULL OR b.QuantityBase-b.ReservedBase<=p.ReorderLevelBaseQuantity THEN 1 ELSE 0 END) AS LowAtDefaultWarehouse
FROM Catalog.Products p CROSS JOIN Inventory.Warehouses w
LEFT JOIN Inventory.StockBalances b ON b.ProductId=p.Id AND b.WarehouseId=w.Id
WHERE w.IsActive=1 AND w.IsDefault=1 AND p.IsActive=1 AND p.TrackInventory=1;
SELECT pm.Code,COUNT(*) AS Payments,SUM(p.Amount) AS PaidAtSale
FROM Sales.SalesPayments p JOIN Sales.PaymentMethods pm ON p.PaymentMethodId=pm.Id WHERE p.Status=1 GROUP BY pm.Code;
