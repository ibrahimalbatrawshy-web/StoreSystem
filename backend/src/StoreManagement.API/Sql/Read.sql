SELECT (SELECT a.Id,a.[Name],a.Kind,a.CreditLimit,
    JSON_QUERY(COALESCE((SELECT [Type],Reference,Amount,Due,InvoiceNumber,CreatedAt FROM dbo.WebEntries WHERE AccountId=a.Id ORDER BY Position FOR JSON PATH),N'[]')) Entries,
    JSON_QUERY(COALESCE((SELECT Previous,[Current],[At] FROM dbo.WebLimits WHERE AccountId=a.Id ORDER BY Position FOR JSON PATH),N'[]')) LimitChanges
    FROM dbo.WebAccounts a ORDER BY a.Id FOR JSON PATH);
SELECT (SELECT p.SupplierId,p.Reference,p.CreatedAt,p.Total,p.Paid,p.Due,
    JSON_QUERY(COALESCE((SELECT Sku,[Name],Unit,Quantity,Cost,Pack,Batch,Expiry,Remaining FROM dbo.WebPurchaseLines WHERE PurchaseId=p.Id ORDER BY Position FOR JSON PATH),N'[]')) Lines
    FROM dbo.WebPurchases p ORDER BY p.Id FOR JSON PATH);
SELECT (SELECT c.Number,c.[At],c.Reason,
    JSON_QUERY(COALESCE((SELECT Sku,[Name],Unit,[Before],Counted FROM dbo.WebCountLines WHERE CountNumber=c.Number ORDER BY Position FOR JSON PATH),N'[]')) Lines
    FROM dbo.WebCounts c ORDER BY c.Number FOR JSON PATH);
SELECT (SELECT b.Id,b.CreatedAt,b.AccountId,b.Paid,b.Due,b.Card,
    JSON_QUERY(COALESCE((SELECT Sku,Quantity FROM dbo.WebBasketLines WHERE BasketId=b.Id ORDER BY Position FOR JSON PATH),N'[]')) Lines
    FROM dbo.WebBaskets b ORDER BY b.Position FOR JSON PATH);
SELECT (SELECT s.Number,s.Drawer,s.Opening,s.OpenedAt,s.ClosedAt,s.Counted,
    JSON_QUERY(COALESCE((SELECT Kind,Amount,Reference,[At] FROM dbo.WebMovements WHERE ShiftNumber=s.Number ORDER BY Position FOR JSON PATH),N'[]')) Movements
    FROM dbo.WebShifts s ORDER BY s.Number FOR JSON PATH);
SELECT (SELECT Number,[At],ExitKind,Sku,Quantity,[Value],PurchaseNumber,Note,Cash FROM dbo.WebStockExits ORDER BY Number FOR JSON PATH);
