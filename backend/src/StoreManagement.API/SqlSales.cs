using System.Data;
using StoreManagement.Domain.Catalog;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using StoreManagement.Application;

// Format 2 keeps the catalog and sales history outside WebStore.Documents.
// The caller holds the store revision lock until the audit and all changes commit.
internal sealed class SqlSales(SqlConnection db, SqlTransaction tx)
{
    public async Task Create()
    {
        await using var command = new SqlCommand("""
            CREATE TABLE dbo.WebProducts (
                Sku nvarchar(64) PRIMARY KEY, Position int NOT NULL UNIQUE,
                [Name] nvarchar(100) NOT NULL, Category nvarchar(60) NOT NULL,
                Unit nvarchar(20) NOT NULL, Barcode nvarchar(20) NOT NULL UNIQUE,
                Price decimal(19,2) NOT NULL CHECK(Price>0),
                Stock decimal(22,3) NOT NULL CONSTRAINT CK_WebProducts_Stock CHECK(Stock>=0), Archived bit NOT NULL,
                LastCost decimal(19,2), OpeningCost decimal(19,2), Pricing nvarchar(max), Aliases nvarchar(max));
            CREATE TABLE dbo.WebInvoices (
                Number int PRIMARY KEY CHECK(Number>0), CreatedAt datetimeoffset(7) NOT NULL,
                AccountId int, AccountName nvarchar(80), Outstanding decimal(19,2) NOT NULL CHECK(Outstanding>=0),
                Due date, SoldBy nvarchar(64), SoldAs nvarchar(20), Card bit NOT NULL, CardPart decimal(19,2) NOT NULL DEFAULT 0, Profile nvarchar(max), CairoMonth char(7) NOT NULL);
            CREATE INDEX IX_WebInvoices_Seller ON dbo.WebInvoices(SoldBy,SoldAs,Number DESC);
            CREATE INDEX IX_WebInvoices_CreatedAt ON dbo.WebInvoices(CreatedAt);
            CREATE TABLE dbo.WebInvoiceLines (
                InvoiceNumber int NOT NULL REFERENCES dbo.WebInvoices(Number),
                Position int NOT NULL, Sku nvarchar(64) NOT NULL REFERENCES dbo.WebProducts(Sku),
                [Name] nvarchar(100) NOT NULL, Unit nvarchar(20) NOT NULL,
                Price decimal(19,2) NOT NULL CHECK(Price>0), Quantity decimal(18,3) NOT NULL CHECK(Quantity>0),
                UnitCost decimal(19,2), Returned decimal(18,3) NOT NULL, Damaged decimal(18,3) NOT NULL, Allocations nvarchar(max),
                PRIMARY KEY(InvoiceNumber,Position), UNIQUE(InvoiceNumber,Sku),
                CHECK(Damaged>=0 AND Returned>=Damaged AND Quantity>=Returned));
            CREATE INDEX IX_WebInvoiceLines_Product ON dbo.WebInvoiceLines(Sku,InvoiceNumber);
            """, db, tx);
        await command.ExecuteNonQueryAsync();
    }

    public const int Window = 50;
    public async Task<Snapshot> Load(Snapshot remaining, bool all = true)
    {
        await using var command = new SqlCommand("""
            SELECT Sku,[Name],Category,Unit,Barcode,Price,Stock,Archived,LastCost,OpeningCost,Pricing,Aliases
                    FROM dbo.WebProducts ORDER BY Position;
            SELECT (SELECT TOP (@take) i.Number,i.CreatedAt,i.AccountId,i.AccountName,i.Outstanding,i.Due,i.SoldBy,i.SoldAs,i.Card,i.CardPart,JSON_QUERY(i.Profile) Profile,
                     (SELECT l.Sku,l.[Name],l.Unit,l.Price,l.Quantity,l.UnitCost,l.Returned,l.Damaged,JSON_QUERY(l.Allocations) Allocations
                      FROM dbo.WebInvoiceLines l WHERE l.InvoiceNumber=i.Number ORDER BY l.Position FOR JSON PATH) AS Lines
                    FROM dbo.WebInvoices i ORDER BY i.Number DESC FOR JSON PATH);
            """, db, tx);
        command.Parameters.AddWithValue("@take",all ? int.MaxValue : Window);
        await using var reader = await command.ExecuteReaderAsync();
        // Stream typed rows instead of buffering one large nvarchar(max) catalog.
        var items = new List<Item>();
        while (await reader.ReadAsync())
            items.Add(new(reader.GetString(0),reader.GetString(1),reader.GetString(2),reader.GetString(3),
                reader.GetString(4),reader.GetDecimal(5),reader.GetDecimal(6),reader.GetBoolean(7),
                reader.IsDBNull(8) ? null : reader.GetDecimal(8),reader.IsDBNull(9) ? null : reader.GetDecimal(9),
                reader.IsDBNull(10) ? null : JsonSerializer.Deserialize<SellingPlan>(reader.GetString(10)),
                reader.IsDBNull(11) ? null : JsonSerializer.Deserialize<string[]>(reader.GetString(11))));
        await reader.NextResultAsync();
        await reader.ReadAsync();
        Invoice[] invoices = reader.IsDBNull(0) ? [] : JsonSerializer.Deserialize<Invoice[]>(reader.GetString(0))!;
        Array.Reverse(invoices);
        var first = all || invoices.Length < Window ? 1 : invoices[0].Number;
        if (invoices.Where((i, index) => i.Number != index + first || i.Lines.Length == 0).Any())
            throw new InvalidDataException("Invalid invoice sequence or missing lines.");
        return remaining with { Items = items.ToArray(), Invoices = invoices };
    }

    public async Task<Invoice[]> ByNumbers(int[] ids)
    {
        await using var cmd=new SqlCommand("""
            SELECT (SELECT i.Number,i.CreatedAt,i.AccountId,i.AccountName,i.Outstanding,i.Due,i.SoldBy,i.SoldAs,i.Card,i.CardPart,
                JSON_QUERY(i.Profile) Profile,(SELECT l.Sku,l.[Name],l.Unit,l.Price,l.Quantity,l.UnitCost,l.Returned,l.Damaged,
                JSON_QUERY(l.Allocations) Allocations FROM dbo.WebInvoiceLines l WHERE l.InvoiceNumber=i.Number ORDER BY l.Position FOR JSON PATH) Lines
                FROM dbo.WebInvoices i JOIN OPENJSON(@ids) WITH (id int '$') j ON j.id=i.Number ORDER BY i.Number FOR JSON PATH)
            """,db,tx);
        cmd.Parameters.Add("@ids",SqlDbType.NVarChar,-1).Value=JsonSerializer.Serialize(ids);
        return JsonSerializer.Deserialize<Invoice[]>((string)(await cmd.ExecuteScalarAsync())!)!;
    }

    public async Task<Invoice[]> Page(InvoicePage query, string? cashier)
    {
        await using var cmd = new SqlCommand("""
            SELECT (SELECT TOP (@take) i.Number,i.CreatedAt,i.AccountId,i.AccountName,i.Outstanding,i.Due,i.SoldBy,i.SoldAs,i.Card,i.CardPart,JSON_QUERY(i.Profile) Profile,
                (SELECT l.Sku,l.[Name],l.Unit,l.Price,l.Quantity,
                    CASE WHEN @cashier IS NULL THEN l.UnitCost END UnitCost,l.Returned,l.Damaged,
                    JSON_QUERY(CASE WHEN @cashier IS NULL THEN l.Allocations END) Allocations
                 FROM dbo.WebInvoiceLines l WHERE l.InvoiceNumber=i.Number ORDER BY l.Position FOR JSON PATH) Lines
              FROM dbo.WebInvoices i WHERE i.Number < @before
                AND (@cashier IS NULL OR (i.SoldAs='cashier' AND i.SoldBy=@cashier
                     AND i.SoldBy COLLATE Latin1_General_100_BIN2=@cashier))
                AND (@mode='all' OR (@mode='credit' AND i.AccountId IS NOT NULL) OR
                     (@mode='due' AND i.Outstanding>0) OR (@mode='card' AND i.Card=1) OR
                     (@mode='cash' AND i.AccountId IS NULL AND (i.Card=0 OR i.CardPart>0)))
                AND (@q='' OR CHARINDEX(@q,i.AccountName)>0 OR CHARINDEX(@q,i.SoldBy)>0 OR
                     CHARINDEX(@q,CONCAT('#',REPLICATE('0',CASE WHEN i.Number<10000 THEN 4-LEN(i.Number) ELSE 0 END),i.Number))>0 OR
                     EXISTS(SELECT 1 FROM dbo.WebInvoiceLines l WHERE l.InvoiceNumber=i.Number
                        AND (CHARINDEX(@q,l.Sku)>0 OR CHARINDEX(@q,l.[Name])>0)))
              ORDER BY i.Number DESC FOR JSON PATH) OPTION(RECOMPILE);
            """,db,tx);
        cmd.Parameters.AddWithValue("@take",query.Limit);
        cmd.Parameters.AddWithValue("@before",query.Before);
        cmd.Parameters.Add("@cashier",SqlDbType.NVarChar,64).Value = (object?)cashier ?? DBNull.Value;
        cmd.Parameters.AddWithValue("@mode",query.Mode);
        cmd.Parameters.AddWithValue("@q",query.Search.Trim());
        var json = await cmd.ExecuteScalarAsync() as string;
        return json == null ? [] : JsonSerializer.Deserialize<Invoice[]>(json)!;
    }

    public async Task<IResult> Summary()
    {
        // Keep historical prices/costs and the original Cairo sale period after refunds.
        await using var cmd = new SqlCommand("""
            WITH amounts AS (SELECT *, CASE WHEN Quantity=1 THEN Price ELSE ROUND(Price*Quantity,2)-CASE WHEN (Price*Quantity*100)%2=0.5 THEN 0.01 ELSE 0 END END AS GrossValue,
                CASE WHEN Returned=0 THEN 0 ELSE ROUND(Price*Returned,2)-CASE WHEN (Price*Returned*100)%2=0.5 THEN 0.01 ELSE 0 END END AS RefundValue FROM dbo.WebInvoiceLines)
            SELECT
              (SELECT CairoMonth AS period,COUNT(*) AS receipts,
                 SUM(CASE WHEN Card=0 THEN 0 WHEN CardPart>0 AND CardPart<net THEN CardPart ELSE net END) AS cardNet,
                 SUM(ROUND(CONVERT(decimal(24,2),net)*rate/(100+rate),2)) AS tax,
                 SUM(ROUND(CONVERT(decimal(24,2),known)*rate/(100+rate),2)) AS knownTax
                 FROM dbo.WebInvoices i CROSS APPLY (SELECT SUM(GrossValue-RefundValue) net,
                    SUM(CASE WHEN UnitCost IS NULL THEN 0 ELSE GrossValue-RefundValue END) known
                    FROM amounts WHERE InvoiceNumber=i.Number) t
                 CROSS APPLY (SELECT COALESCE(CONVERT(decimal(6,2),JSON_VALUE(i.Profile,'$.Rate')),0) rate) profile GROUP BY CairoMonth FOR JSON PATH) periods,
              (SELECT i.CairoMonth AS period,i.Card AS card,l.Sku AS sku,MAX(l.[Name]) AS name,l.Unit AS unit,
                l.Price AS price,l.UnitCost AS unitCost,SUM(l.Quantity) AS quantity, SUM(l.GrossValue) AS grossValue, SUM(l.RefundValue) AS refundValue,
                SUM(l.Returned) AS returned,SUM(l.Damaged) AS damaged
               FROM dbo.WebInvoices i JOIN amounts l ON i.Number=l.InvoiceNumber
               GROUP BY i.CairoMonth,i.Card,l.Sku,l.Unit,l.Price,l.UnitCost ORDER BY i.CairoMonth,l.Sku FOR JSON PATH, INCLUDE_NULL_VALUES) lines,
              (SELECT i.SoldBy COLLATE Latin1_General_100_BIN2 AS seller,COUNT(DISTINCT i.Number) AS [count],
                SUM(l.GrossValue-l.RefundValue)*100 AS sales
               FROM dbo.WebInvoices i JOIN amounts l ON i.Number=l.InvoiceNumber
               WHERE i.SoldBy IS NOT NULL GROUP BY i.SoldBy COLLATE Latin1_General_100_BIN2 FOR JSON PATH) sellers
            FOR JSON PATH, WITHOUT_ARRAY_WRAPPER;
            """,db,tx) { CommandTimeout = 120 };
        await using var rows = await cmd.ExecuteReaderAsync();
        var json = new System.Text.StringBuilder();
        while (await rows.ReadAsync()) json.Append(rows.GetString(0));
        return Results.Text(json.ToString(), "application/json");
    }

    public async Task Save(Snapshot? previous, Snapshot current)
    {
        if (previous?.Version == current.Version) return;
        // New items are prepended. Negative positions preserve ordering without rewriting older rows.
        var added = current.Items.Length - (previous?.Items.Length ?? 0);
        var products = current.Items.Select((item, index) => (item, index))
            .Where(p => previous == null || p.index < added || p.item != previous.Items[p.index - added])
            .Select(p => new { Position = p.index, p.item.Sku, p.item.Name, p.item.Category, p.item.Unit,
                p.item.Barcode, p.item.Price, p.item.Stock, p.item.Archived, p.item.LastCost, p.item.OpeningCost,
                Pricing = p.item.Plan == null ? null : JsonSerializer.Serialize(p.item.Plan),
                Aliases = p.item.Aliases == null ? null : JsonSerializer.Serialize(p.item.Aliases) }).ToArray();
        var invoices = current.Invoices.Where((invoice, index) =>
            previous == null || index >= previous.Invoices.Length || !ReferenceEquals(invoice, previous.Invoices[index])).ToArray();
        // Historical invoices are immutable except for settlement and refunds.
        // Initial migration backfills totals after the sales tables are ready.
        if (previous != null)
        {
            foreach (var invoice in invoices.Where(i => i.SoldAs == "cashier" && i.SoldBy != null))
            {
                var old = previous.Invoices.FirstOrDefault(i => i.Number == invoice.Number);
                await using var totals = new SqlCommand("""
                    UPDATE dbo.WebCashierSales SET Receipts=Receipts+@count,Net=Net+@delta WHERE Employee=@name;
                    IF @@ROWCOUNT=0 INSERT dbo.WebCashierSales VALUES(@name,@count,@delta);
                    """,db,tx);
                totals.Parameters.AddWithValue("@name",invoice.SoldBy!);
                totals.Parameters.AddWithValue("@count",old == null ? 1 : 0);
                totals.Parameters.AddWithValue("@delta",invoice.Total-invoice.Refunded-((old?.Total??0)-(old?.Refunded??0)));
                await totals.ExecuteNonQueryAsync();
            }
        }
        if (products.Length == 0 && invoices.Length == 0) return;

        await using var command = new SqlCommand("""
            SELECT * INTO #Products FROM OPENJSON(@products) WITH (
                Position int, Sku nvarchar(64), [Name] nvarchar(100), Category nvarchar(60),
                Unit nvarchar(20), Barcode nvarchar(20), Price decimal(19,2), Stock decimal(22,3),
                Archived bit, LastCost decimal(19,2), OpeningCost decimal(19,2), Pricing nvarchar(max), Aliases nvarchar(max));
            UPDATE p SET [Name]=s.[Name], Category=s.Category, Unit=s.Unit, Barcode=s.Barcode,
                Price=s.Price, Stock=s.Stock, Archived=s.Archived, LastCost=s.LastCost, OpeningCost=s.OpeningCost, Pricing=s.Pricing, Aliases=s.Aliases
                FROM dbo.WebProducts p JOIN #Products s ON p.Sku=s.Sku;
            DECLARE @first int = COALESCE((SELECT MIN(Position) FROM dbo.WebProducts),0);
            INSERT dbo.WebProducts(Sku,Position,[Name],Category,Unit,Barcode,Price,Stock,Archived,LastCost,OpeningCost,Pricing,Aliases)
                SELECT Sku,@first-@added+Position,[Name],Category,Unit,Barcode,Price,Stock,Archived,LastCost,OpeningCost,Pricing,Aliases
                FROM #Products s WHERE NOT EXISTS(SELECT 1 FROM dbo.WebProducts p WHERE p.Sku=s.Sku);

            SELECT * INTO #Invoices FROM OPENJSON(@invoices) WITH (
                Number int, CreatedAt datetimeoffset(7), AccountId int, AccountName nvarchar(80),
                Outstanding decimal(19,2), Due date, SoldBy nvarchar(64), SoldAs nvarchar(20), Card bit, CardPart decimal(19,2),
                Profile nvarchar(max) AS JSON, Lines nvarchar(max) AS JSON);
            UPDATE i SET Outstanding=s.Outstanding FROM dbo.WebInvoices i JOIN #Invoices s ON i.Number=s.Number;
            INSERT dbo.WebInvoices(Number,CreatedAt,AccountId,AccountName,Outstanding,Due,SoldBy,SoldAs,Card,CardPart,Profile,CairoMonth)
                SELECT Number,CreatedAt,AccountId,AccountName,Outstanding,Due,SoldBy,SoldAs,Card,CardPart,Profile,
                    CONVERT(char(7),CAST(CreatedAt AT TIME ZONE 'Egypt Standard Time' AS date),126)
                FROM #Invoices s WHERE NOT EXISTS(SELECT 1 FROM dbo.WebInvoices i WHERE i.Number=s.Number);

            SELECT i.Number,CONVERT(int,j.[key]) AS Position,l.* INTO #Lines
                FROM #Invoices i CROSS APPLY OPENJSON(i.Lines) j
                CROSS APPLY OPENJSON(j.value) WITH (Sku nvarchar(64), [Name] nvarchar(100), Unit nvarchar(20),
                    Price decimal(19,2), Quantity decimal(18,3), UnitCost decimal(19,2), Returned decimal(18,3), Damaged decimal(18,3), Allocations nvarchar(max) AS JSON) l;
            UPDATE l SET Returned=s.Returned, Damaged=s.Damaged FROM dbo.WebInvoiceLines l
                JOIN #Lines s ON s.Number=l.InvoiceNumber AND s.Position=l.Position;
            INSERT dbo.WebInvoiceLines(InvoiceNumber,Position,Sku,[Name],Unit,Price,Quantity,UnitCost,Returned,Damaged,Allocations)
                SELECT Number,Position,Sku,[Name],Unit,Price,Quantity,UnitCost,Returned,Damaged,Allocations FROM #Lines s
                WHERE NOT EXISTS(SELECT 1 FROM dbo.WebInvoiceLines l WHERE l.InvoiceNumber=s.Number AND l.Position=s.Position);
            DROP TABLE #Lines,#Invoices,#Products;
            """, db, tx);
        command.Parameters.Add("@added",SqlDbType.Int).Value = added;
        command.Parameters.Add("@products", SqlDbType.NVarChar,-1).Value = JsonSerializer.Serialize(products);
        command.Parameters.Add("@invoices", SqlDbType.NVarChar,-1).Value = JsonSerializer.Serialize(invoices, SqlWorkspace.Json);
        await command.ExecuteNonQueryAsync();
    }
}

internal record InvoicePage(Guid Version, int Before = int.MaxValue, int Limit = 50, string Mode = "all", string Search = "");
internal record ReportRequest(Guid Version);
