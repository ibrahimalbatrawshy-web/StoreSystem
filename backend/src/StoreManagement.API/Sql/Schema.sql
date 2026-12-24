-- Version 2 used whole units even for weighed products.
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('dbo.WebProducts') AND name='Stock' AND scale=0)
BEGIN
    DECLARE @constraint sysname = (SELECT name FROM sys.check_constraints
        WHERE parent_object_id=OBJECT_ID('dbo.WebProducts') AND parent_column_id=COLUMNPROPERTY(OBJECT_ID('dbo.WebProducts'),'Stock','ColumnId'));
    IF @constraint IS NOT NULL
    BEGIN
        DECLARE @ddl nvarchar(400)=N'ALTER TABLE dbo.WebProducts DROP CONSTRAINT '+QUOTENAME(@constraint);
        EXEC sys.sp_executesql @ddl;
    END;
    ALTER TABLE dbo.WebProducts ALTER COLUMN Stock decimal(22,3) NOT NULL;
    ALTER TABLE dbo.WebProducts ADD CONSTRAINT CK_WebProducts_Stock CHECK(Stock>=0);
END;

IF COL_LENGTH('dbo.WebInvoices','CairoMonth') IS NULL
BEGIN
    ALTER TABLE dbo.WebInvoices ADD CairoMonth char(7);
    EXEC(N'UPDATE dbo.WebInvoices SET CairoMonth=CONVERT(char(7),CAST(CreatedAt AT TIME ZONE ''Egypt Standard Time'' AS date),126)');
    ALTER TABLE dbo.WebInvoices ALTER COLUMN CairoMonth char(7) NOT NULL;
END;
CREATE TABLE dbo.WebRevision(Id int PRIMARY KEY CHECK(Id=1), Version uniqueidentifier NOT NULL,
    Sales decimal(28,2) NOT NULL, DemoOpening decimal(19,2) NOT NULL);
CREATE TABLE dbo.WebCashierSales(Employee nvarchar(64) COLLATE Latin1_General_100_BIN2 PRIMARY KEY,
    Receipts int NOT NULL, Net decimal(28,2) NOT NULL);
INSERT dbo.WebCashierSales
    SELECT i.SoldBy COLLATE Latin1_General_100_BIN2,COUNT(DISTINCT i.Number),SUM(l.Price*(l.Quantity-l.Returned))
    FROM dbo.WebInvoices i JOIN dbo.WebInvoiceLines l ON i.Number=l.InvoiceNumber
    WHERE i.SoldAs='cashier' AND i.SoldBy IS NOT NULL GROUP BY i.SoldBy COLLATE Latin1_General_100_BIN2;
CREATE TABLE dbo.WebEmployees(Position int PRIMARY KEY, [Name] nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL UNIQUE,
    [Role] varchar(12) NOT NULL CHECK([Role] IN ('manager','cashier')), [Hash] nvarchar(512) NOT NULL, Active bit NOT NULL);
CREATE TABLE dbo.WebAccounts(Id int PRIMARY KEY, [Name] nvarchar(80) NOT NULL, Kind varchar(16) NOT NULL,
    CreditLimit decimal(19,2) CHECK(CreditLimit>=0));
CREATE TABLE dbo.WebEntries(AccountId int REFERENCES dbo.WebAccounts NOT NULL, Position int NOT NULL,
    [Type] varchar(20) NOT NULL, Reference nvarchar(60) NOT NULL, Amount decimal(19,2) NOT NULL,
    Due date, InvoiceNumber int REFERENCES dbo.WebInvoices, CreatedAt datetimeoffset(7) NOT NULL, PRIMARY KEY(AccountId,Position));
CREATE INDEX IX_WebEntries_Reference ON dbo.WebEntries(AccountId,Reference) INCLUDE(Amount);
CREATE TABLE dbo.WebLimits(AccountId int REFERENCES dbo.WebAccounts NOT NULL, Position int NOT NULL,
    Previous decimal(19,2), [Current] decimal(19,2), [At] datetimeoffset(7) NOT NULL, PRIMARY KEY(AccountId,Position));
CREATE TABLE dbo.WebPurchases(Id int PRIMARY KEY, SupplierId int REFERENCES dbo.WebAccounts NOT NULL,
    Reference nvarchar(60) COLLATE Latin1_General_100_BIN2 NOT NULL, CreatedAt datetimeoffset(7) NOT NULL,
    Total decimal(19,2) NOT NULL, Paid decimal(19,2) NOT NULL, Due date, CHECK(Paid BETWEEN 0 AND Total), UNIQUE(SupplierId,Reference));
CREATE TABLE dbo.WebPurchaseLines(PurchaseId int REFERENCES dbo.WebPurchases NOT NULL, Position int NOT NULL,
    Sku nvarchar(64) REFERENCES dbo.WebProducts NOT NULL, [Name] nvarchar(100) NOT NULL, Unit nvarchar(20) NOT NULL,
    Quantity decimal(18,3) NOT NULL CHECK(Quantity>0), Cost decimal(19,2) NOT NULL CHECK(Cost>0), PRIMARY KEY(PurchaseId,Position));
CREATE TABLE dbo.WebCounts(Number int PRIMARY KEY, [At] datetimeoffset(7) NOT NULL, Reason nvarchar(160) NOT NULL);
CREATE TABLE dbo.WebCountLines(CountNumber int REFERENCES dbo.WebCounts NOT NULL, Position int NOT NULL,
    Sku nvarchar(64) REFERENCES dbo.WebProducts NOT NULL, [Name] nvarchar(100) NOT NULL, Unit nvarchar(20) NOT NULL,
    [Before] decimal(22,3) NOT NULL, Counted decimal(22,3) NOT NULL CHECK(Counted>=0), PRIMARY KEY(CountNumber,Position));
CREATE TABLE dbo.WebBaskets(Id uniqueidentifier PRIMARY KEY, Position int NOT NULL, CreatedAt datetimeoffset(7) NOT NULL,
    AccountId int REFERENCES dbo.WebAccounts, Paid decimal(19,2) NOT NULL, Due date, Card bit NOT NULL);
CREATE TABLE dbo.WebBasketLines(BasketId uniqueidentifier NOT NULL REFERENCES dbo.WebBaskets ON DELETE CASCADE,
    Position int NOT NULL, Sku nvarchar(64) REFERENCES dbo.WebProducts NOT NULL, Quantity decimal(18,3) NOT NULL CHECK(Quantity>0),
    PRIMARY KEY(BasketId,Position));
CREATE TABLE dbo.WebShifts(Number int PRIMARY KEY, Drawer nvarchar(64) COLLATE Latin1_General_100_BIN2 NOT NULL,
    Opening decimal(19,2) NOT NULL CHECK(Opening>=0), OpenedAt datetimeoffset(7) NOT NULL,
    ClosedAt datetimeoffset(7), Counted decimal(19,2), CHECK(Counted>=0));
CREATE UNIQUE INDEX UX_WebShifts_Open ON dbo.WebShifts(Drawer) WHERE ClosedAt IS NULL;
CREATE TABLE dbo.WebMovements(ShiftNumber int REFERENCES dbo.WebShifts NOT NULL, Position int NOT NULL,
    Kind varchar(20) NOT NULL, Amount decimal(19,2) NOT NULL, Reference nvarchar(256) NOT NULL, [At] datetimeoffset(7) NOT NULL,
    PRIMARY KEY(ShiftNumber,Position));
CREATE INDEX IX_WebMovements_Date ON dbo.WebMovements([At],Kind) INCLUDE(Amount);
CREATE TABLE dbo.WebEvents(Id int PRIMARY KEY, [At] datetimeoffset(7) NOT NULL, Actor nvarchar(32) NOT NULL,
    Category nvarchar(64) NOT NULL, Title nvarchar(256) NOT NULL, Summary nvarchar(max) NOT NULL, Employee nvarchar(64));
CREATE TABLE dbo.WebEventDetails(EventId int REFERENCES dbo.WebEvents NOT NULL, Position int NOT NULL,
    Detail nvarchar(max) NOT NULL, PRIMARY KEY(EventId,Position));
