UPDATE dbo.WebRevision SET Version=@version,Sales=@sales,DemoOpening=@opening WHERE Id=1;
IF @@ROWCOUNT=0 INSERT dbo.WebRevision VALUES(1,@version,@sales,@opening);

IF @employees IS NOT NULL
BEGIN
    DELETE FROM dbo.WebEmployees;
    INSERT dbo.WebEmployees
        SELECT j.[key],s.[Name],s.[Role],s.[Hash],s.Active FROM OPENJSON(@employees) j
        CROSS APPLY OPENJSON(j.value) WITH ([Name] nvarchar(64),[Role] varchar(12),[Hash] nvarchar(512),Active bit) s;
END;

INSERT dbo.WebEvents
    SELECT Id,[At],Actor,Category,Title,Summary,Employee FROM OPENJSON(@events)
    WITH (Id int,[At] datetimeoffset(7),Actor nvarchar(32),Category nvarchar(64),Title nvarchar(256),Summary nvarchar(max),Employee nvarchar(64));
INSERT dbo.WebEventDetails
    SELECT e.Id,j.[key],j.value FROM OPENJSON(@events) WITH(Id int,Details nvarchar(max) AS JSON) e
    CROSS APPLY OPENJSON(e.Details) j;

SELECT * INTO #Accounts FROM OPENJSON(@accounts) WITH(Id int,[Name] nvarchar(80),Kind varchar(16),CreditLimit decimal(19,2),
    Entries nvarchar(max) AS JSON,LimitChanges nvarchar(max) AS JSON,EntryOffset int,LimitOffset int);
UPDATE a SET CreditLimit=s.CreditLimit FROM dbo.WebAccounts a JOIN #Accounts s ON a.Id=s.Id;
INSERT dbo.WebAccounts SELECT Id,[Name],Kind,CreditLimit FROM #Accounts s
    WHERE NOT EXISTS(SELECT 1 FROM dbo.WebAccounts a WHERE a.Id=s.Id);
INSERT dbo.WebEntries SELECT a.Id,a.EntryOffset+CONVERT(int,j.[key]),e.[Type],e.Reference,e.Amount,e.Due,e.InvoiceNumber,e.CreatedAt
    FROM #Accounts a CROSS APPLY OPENJSON(a.Entries) j CROSS APPLY OPENJSON(j.value)
    WITH ([Type] varchar(20),Reference nvarchar(60),Amount decimal(19,2),Due date,InvoiceNumber int,CreatedAt datetimeoffset(7)) e;
INSERT dbo.WebLimits SELECT a.Id,a.LimitOffset+CONVERT(int,j.[key]),l.Previous,l.[Current],l.[At]
    FROM #Accounts a CROSS APPLY OPENJSON(a.LimitChanges) j CROSS APPLY OPENJSON(j.value)
    WITH (Previous decimal(19,2),[Current] decimal(19,2),[At] datetimeoffset(7)) l;

SELECT @offset+CONVERT(int,j.[key])+1 AS Id,s.* INTO #Purchases FROM OPENJSON(@purchases) j CROSS APPLY OPENJSON(j.value)
    WITH (SupplierId int,Reference nvarchar(60),CreatedAt datetimeoffset(7),Total decimal(19,2),
        Paid decimal(19,2),Due date,Lines nvarchar(max) AS JSON) s;
INSERT dbo.WebPurchases SELECT Id,SupplierId,Reference,CreatedAt,Total,Paid,Due FROM #Purchases;
INSERT dbo.WebPurchaseLines SELECT p.Id,j.[key],l.Sku,l.[Name],l.Unit,l.Quantity,l.Cost,l.Pack,l.Batch,l.Expiry,l.Remaining
    FROM #Purchases p CROSS APPLY OPENJSON(p.Lines) j CROSS APPLY OPENJSON(j.value)
    WITH (Sku nvarchar(64),[Name] nvarchar(100),Unit nvarchar(20),Quantity decimal(18,3),Cost decimal(19,2),
        Pack int,Batch nvarchar(50),Expiry date,Remaining decimal(18,3)) l;
UPDATE l SET Remaining=c.Remaining FROM dbo.WebPurchaseLines l
    JOIN OPENJSON(@lotChanges) WITH(PurchaseId int,Position int,Remaining decimal(18,3)) c
    ON l.PurchaseId=c.PurchaseId AND l.Position=c.Position;
INSERT dbo.WebStockExits SELECT * FROM OPENJSON(@exits) WITH(Number int,[At] datetimeoffset(7),ExitKind varchar(16),
    Sku nvarchar(64),Quantity decimal(18,3),[Value] decimal(19,2),PurchaseNumber int,Note nvarchar(120),Cash decimal(19,2));
SELECT * INTO #Counts FROM OPENJSON(@counts) WITH(Number int,[At] datetimeoffset(7),Reason nvarchar(160),Lines nvarchar(max) AS JSON);
INSERT dbo.WebCounts SELECT Number,[At],Reason FROM #Counts;
INSERT dbo.WebCountLines SELECT c.Number,j.[key],l.Sku,l.[Name],l.Unit,l.[Before],l.Counted
    FROM #Counts c CROSS APPLY OPENJSON(c.Lines) j CROSS APPLY OPENJSON(j.value)
    WITH (Sku nvarchar(64),[Name] nvarchar(100),Unit nvarchar(20),[Before] decimal(22,3),Counted decimal(22,3)) l;

IF @baskets IS NOT NULL
BEGIN
    -- Bounded to thirty editable drafts. Only replace them when a basket command commits.
    DELETE FROM dbo.WebBaskets;
    INSERT dbo.WebBaskets SELECT b.Id,j.[key],b.CreatedAt,b.AccountId,b.Paid,b.Due,b.Card
        FROM OPENJSON(@baskets) j CROSS APPLY OPENJSON(j.value)
        WITH (Id uniqueidentifier,CreatedAt datetimeoffset(7),AccountId int,Paid decimal(19,2),Due date,Card bit) b;
    INSERT dbo.WebBasketLines SELECT b.Id,j.[key],l.Sku,l.Quantity
        FROM OPENJSON(@baskets) WITH(Id uniqueidentifier,Lines nvarchar(max) AS JSON) b CROSS APPLY OPENJSON(b.Lines) j
        CROSS APPLY OPENJSON(j.value) WITH(Sku nvarchar(64),Quantity decimal(18,3)) l;
END;

SELECT * INTO #Shifts FROM OPENJSON(@shifts) WITH(Number int,Drawer nvarchar(64),Opening decimal(19,2),OpenedAt datetimeoffset(7),
    ClosedAt datetimeoffset(7),Counted decimal(19,2),MovementOffset int,Movements nvarchar(max) AS JSON);
UPDATE d SET ClosedAt=s.ClosedAt,Counted=s.Counted FROM dbo.WebShifts d JOIN #Shifts s ON d.Number=s.Number;
INSERT dbo.WebShifts SELECT Number,Drawer,Opening,OpenedAt,ClosedAt,Counted FROM #Shifts s
    WHERE NOT EXISTS(SELECT 1 FROM dbo.WebShifts d WHERE d.Number=s.Number);
INSERT dbo.WebMovements SELECT s.Number,s.MovementOffset+CONVERT(int,j.[key]),m.Kind,m.Amount,m.Reference,m.[At]
    FROM #Shifts s CROSS APPLY OPENJSON(s.Movements) j CROSS APPLY OPENJSON(j.value)
    WITH (Kind varchar(20),Amount decimal(19,2),Reference nvarchar(256),[At] datetimeoffset(7)) m;
DROP TABLE #Shifts,#Accounts,#Purchases,#Counts;
