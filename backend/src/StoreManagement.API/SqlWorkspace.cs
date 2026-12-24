using System.Data;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using StoreManagement.Application;

// Single local store. Lock its revision until the document, credentials and audit rows commit.
internal sealed class SqlWorkspace(string connectionString)
{
    public DemoSession Session { get; } = new([], persistent: true);
    private string? activation;
    private Snapshot? committed;
    private readonly string activationPath = Path.Combine(AppContext.BaseDirectory, "first-run.txt");
    internal static readonly JsonSerializerOptions Json = new() { IgnoreReadOnlyProperties = true };

    public async Task Initialize()
    {
        var database = new SqlConnectionStringBuilder(connectionString).InitialCatalog;
        if (database != "SystemStoreWeb" && !database.StartsWith("SystemStoreWebTest_", StringComparison.Ordinal))
            throw new InvalidOperationException("Use a separate SystemStoreWeb database.");
        await using var db = new SqlConnection(connectionString);
        await db.OpenAsync();
        await using var tx = (SqlTransaction)await db.BeginTransactionAsync();
        await using var init = new SqlCommand("""
            SET XACT_ABORT ON;
            DECLARE @lock int;
            EXEC @lock=sys.sp_getapplock @Resource='SystemStoreWebSchema', @LockMode='Exclusive', @LockTimeout=15000;
            IF @lock<0 THROW 50000,'Store schema busy',1;
            IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('dbo.WebInvoiceLines') AND name='Quantity' AND system_type_id=56)
            BEGIN
                DECLARE @dropWebInvoiceLines nvarchar(max)=N'';
                SELECT @dropWebInvoiceLines+=N'ALTER TABLE dbo.WebInvoiceLines DROP CONSTRAINT '+QUOTENAME(name)+N';'
                FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID('dbo.WebInvoiceLines') AND definition LIKE '%Quantity%';
                EXEC sys.sp_executesql @dropWebInvoiceLines;
                ALTER TABLE dbo.WebInvoiceLines ALTER COLUMN Quantity decimal(18,3) NOT NULL;
                ALTER TABLE dbo.WebInvoiceLines ALTER COLUMN Returned decimal(18,3) NOT NULL;
                ALTER TABLE dbo.WebInvoiceLines ALTER COLUMN Damaged decimal(18,3) NOT NULL;
                ALTER TABLE dbo.WebInvoiceLines ADD CONSTRAINT CK_WebInvoiceLines_Quantities CHECK(Quantity>0 AND Damaged>=0 AND Returned>=Damaged AND Quantity>=Returned);
            END;
            IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('dbo.WebPurchaseLines') AND name='Quantity' AND system_type_id=56)
            BEGIN
                DECLARE @dropWebPurchaseLines nvarchar(max)=N'';
                SELECT @dropWebPurchaseLines+=N'ALTER TABLE dbo.WebPurchaseLines DROP CONSTRAINT '+QUOTENAME(name)+N';'
                FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID('dbo.WebPurchaseLines') AND definition LIKE '%Quantity%';
                EXEC sys.sp_executesql @dropWebPurchaseLines;
                ALTER TABLE dbo.WebPurchaseLines ALTER COLUMN Quantity decimal(18,3) NOT NULL;
                ALTER TABLE dbo.WebPurchaseLines ADD CONSTRAINT CK_WebPurchaseLines_Quantities CHECK(Quantity>0);
            END;
            IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID('dbo.WebBasketLines') AND name='Quantity' AND system_type_id=56)
            BEGIN
                DECLARE @dropWebBasketLines nvarchar(max)=N'';
                SELECT @dropWebBasketLines+=N'ALTER TABLE dbo.WebBasketLines DROP CONSTRAINT '+QUOTENAME(name)+N';'
                FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID('dbo.WebBasketLines') AND definition LIKE '%Quantity%';
                EXEC sys.sp_executesql @dropWebBasketLines;
                ALTER TABLE dbo.WebBasketLines ALTER COLUMN Quantity decimal(18,3) NOT NULL;
                ALTER TABLE dbo.WebBasketLines ADD CONSTRAINT CK_WebBasketLines_Quantities CHECK(Quantity>0);
            END;
            IF OBJECT_ID('dbo.WebInvoiceLines','U') IS NOT NULL AND COL_LENGTH('dbo.WebInvoiceLines','Allocations') IS NULL
                ALTER TABLE dbo.WebInvoiceLines ADD Allocations nvarchar(max);
            IF OBJECT_ID('dbo.WebProducts','U') IS NOT NULL AND COL_LENGTH('dbo.WebProducts','Pricing') IS NULL
                ALTER TABLE dbo.WebProducts ADD Pricing nvarchar(max), Aliases nvarchar(max);
            IF OBJECT_ID('dbo.WebInvoices','U') IS NOT NULL AND COL_LENGTH('dbo.WebInvoices','CardPart') IS NULL
                ALTER TABLE dbo.WebInvoices ADD CardPart decimal(19,2) NOT NULL DEFAULT 0;
            IF OBJECT_ID('dbo.WebStore', 'U') IS NULL
            BEGIN
                CREATE TABLE dbo.WebStore (
                    Id int PRIMARY KEY CHECK (Id=1), FormatVersion int NOT NULL,
                    Documents nvarchar(max) NOT NULL CHECK(ISJSON(Documents)=1),
                    Employees nvarchar(max) NOT NULL CHECK(ISJSON(Employees)=1),
                    UpdatedUtc datetime2 NOT NULL DEFAULT SYSUTCDATETIME());
                CREATE TABLE dbo.WebAudit (
                    Id int PRIMARY KEY, Entry nvarchar(max) NOT NULL CHECK(ISJSON(Entry)=1));
                INSERT dbo.WebStore(Id, FormatVersion, Documents, Employees) VALUES (1,1,@empty,N'[]');
            END;
            IF COL_LENGTH('dbo.WebStore','ControlJson') IS NULL ALTER TABLE dbo.WebStore ADD ControlJson nvarchar(max);
            IF OBJECT_ID('dbo.WebInvoices','U') IS NOT NULL AND COL_LENGTH('dbo.WebInvoices','Profile') IS NULL
                ALTER TABLE dbo.WebInvoices ADD Profile nvarchar(max);
            SELECT Employees, FormatVersion, Documents FROM dbo.WebStore WITH (UPDLOCK,HOLDLOCK) WHERE Id=1;
            """,db,tx);
        var empty = new Snapshot(Guid.NewGuid(), [], 0m, [], []) { DemoOpening = 0m };
        init.Parameters.Add("@empty", SqlDbType.NVarChar, -1).Value = JsonSerializer.Serialize(empty,Json);
        int format;
        string stored, documents;
        await using (var reader = await init.ExecuteReaderAsync())
        {
            if (!await reader.ReadAsync()) throw new InvalidDataException("Missing store.");
            stored = reader.GetString(0);
            format = reader.GetInt32(1);
            documents = reader.GetString(2);
        }
        var operations = new SqlOperations(db,tx);
        await operations.EnsureSettings();
        if (format is 1 or 2)
        {
            var legacy = Deserialize<Snapshot>(documents);
            var employees = Deserialize<DemoSession.Employee[]>(stored);
            var events = new List<AuditEntry>();
            await using (var read = new SqlCommand("SELECT Entry FROM dbo.WebAudit ORDER BY Id",db,tx))
            await using (var rows = await read.ExecuteReaderAsync())
                while (await rows.ReadAsync()) events.Add(Deserialize<AuditEntry>(rows.GetString(0)));

            var sales = new SqlSales(db,tx);
            if (format == 1)
            {
                await sales.Create();
                await sales.Save(null, legacy);
            }
            else legacy = await sales.Load(legacy);
            if (legacy.Sales != legacy.Invoices.Sum(i => i.Total - i.Refunded))
                throw new InvalidDataException("Sales migration reconciliation failed.");
            await operations.Create();
            await operations.EnsureLots();
            await operations.Save(null,legacy,employees,events);
            var check = await operations.Load(await sales.Load(empty with { Version=legacy.Version, Sales=legacy.Sales, DemoOpening=legacy.DemoOpening }));
            var restoredStaff = await operations.Employees();
            if (!Equivalent(legacy,check) || !employees.SequenceEqual(restoredStaff) ||
                !Equivalent(events,await operations.Audit(int.MaxValue)))
                throw new InvalidDataException("Relational migration reconciliation failed.");

            await using var upgrade = new SqlCommand("""
                ALTER TABLE dbo.WebInvoices ADD CONSTRAINT FK_WebInvoices_Account
                    FOREIGN KEY(AccountId) REFERENCES dbo.WebAccounts(Id);
                UPDATE dbo.WebStore SET Documents=N'{}',Employees=N'[]',FormatVersion=3 WHERE Id=1;
                DELETE FROM dbo.WebAudit;
                """,db,tx);
            await upgrade.ExecuteNonQueryAsync();
        }
        else if (format != 3) throw new InvalidDataException("Unknown store format.");
        else await operations.EnsureLots();
        var configured = (await operations.Employees()).Length > 0;
        await tx.CommitAsync();
        if (!configured)
        {
            activation = Guid.NewGuid().ToString("N");
            await File.WriteAllTextAsync(activationPath, activation);
            Console.WriteLine($"First setup code file: {activationPath}");
        }
    }

    private static bool Equivalent(object a, object b) =>
        JsonElement.DeepEquals(JsonSerializer.SerializeToElement(a, Json), JsonSerializer.SerializeToElement(b, Json));

    private static T Deserialize<T>(string value) =>
        JsonSerializer.Deserialize<T>(value,Json) ?? throw new InvalidDataException("Invalid store data.");

    public async Task<object?> Run(EndpointFilterInvocationContext ctx, Func<Task<object?>> execute)
    {
        await using var db = new SqlConnection(connectionString);
        await db.OpenAsync();
        await using var tx = (SqlTransaction)await db.BeginTransactionAsync();
        await using var read = new SqlCommand("""
            SELECT Version, Sales, DemoOpening FROM dbo.WebRevision WITH (UPDLOCK,HOLDLOCK) WHERE Id=1;
            """,db,tx);
        Snapshot saved;
        await using (var reader = await read.ExecuteReaderAsync())
        {
            if (!await reader.ReadAsync()) throw new InvalidDataException("Missing store.");
            saved = new Snapshot(reader.GetGuid(0),[],reader.GetDecimal(1),[],[]) { DemoOpening = reader.GetDecimal(2) };
        }
        var sales = new SqlSales(db,tx);
        var operations = new SqlOperations(db,tx);
        saved = committed?.Version == saved.Version ? committed : await operations.Load(await sales.Load(saved, all:false));
        Session.SalesReader = sales;
        Session.LastSavedNumber = saved.Receipts;
        Session.CashierSales.Clear();
        await using (var totals = new SqlCommand("SELECT Employee,Receipts,Net FROM dbo.WebCashierSales",db,tx))
        await using (var rows = await totals.ExecuteReaderAsync())
            while (await rows.ReadAsync())
                Session.CashierSales.Add(rows.GetString(0),(rows.GetInt32(1),rows.GetDecimal(2)));
        // Load an older invoice only when the requested action needs to change it.
        int? target = ctx.Arguments.OfType<Refund>().FirstOrDefault()?.Number;
        if (ctx.Arguments.OfType<AccountCommand>().FirstOrDefault() is { Action: "payment", OldestFirst:true } fifo &&
            saved.Accounts.FirstOrDefault(a=>a.Id==fifo.AccountId) is { } buyer && fifo.Amount>0 && fifo.Amount<=buyer.Balance)
        {
            var ids=DemoStore.Distribute(buyer,fifo.Amount).Select(p=>p.Debt.InvoiceNumber).OfType<int>()
                .Except(saved.Invoices.Select(i=>i.Number)).ToArray();
            if(ids.Length>0)
            {
                var older=await sales.ByNumbers(ids);
                saved=saved with {Invoices=[..older,..saved.Invoices]};
            }
        }
        else if (ctx.Arguments.OfType<AccountCommand>().FirstOrDefault() is { Action: "payment" } payment)
            target = saved.Accounts.FirstOrDefault(a => a.Id == payment.AccountId)?.Entries
                .FirstOrDefault(e => e.Reference == payment.Reference?.Trim())?.InvoiceNumber;
        if (target is > 0 && target < saved.Invoices.FirstOrDefault()?.Number)
        {
            var old = await sales.Page(new(saved.Version,target.Value+1,1),null);
            if (old.SingleOrDefault()?.Number != target) throw new InvalidDataException("Missing referenced invoice.");
            saved = saved with { Invoices = [old[0], ..saved.Invoices] };
        }
        var accounts = await operations.Employees();
        Session.Restore(saved,accounts,await operations.Audit());
        var configured = Session.Configured;
        if (!configured && ctx.Arguments.OfType<StaffSetup>().FirstOrDefault() is { } input
            && (activation == null || input.Activation?.Trim() != activation))
            return Results.Json(new {code="activation"}, statusCode:403);

        var sequence = Session.Audit.Sequence;
        var version = Session.Store.Read().Version;
        var result = await execute();
        if (Session.Audit.Sequence != sequence || Session.Store.Read().Version != version)
        {
            var current = Session.Store.Read();
            await sales.Save(saved, current);
            var staff = Session.AccountsForStorage();
            await operations.Save(saved,current,accounts.SequenceEqual(staff) ? null : staff,Session.Audit.Since(sequence));
        }
        await tx.CommitAsync();
        committed = Session.Store.Read();
        if (committed.Invoices.Length > SqlSales.Window)
            committed = committed with { Invoices = committed.Invoices[^SqlSales.Window..] };
        if (!configured && Session.Configured)
        {
            activation = null;
            try { File.Delete(activationPath); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.Error.WriteLine("Expired setup file could not be removed."); }
        }
        return result;
    }
}
