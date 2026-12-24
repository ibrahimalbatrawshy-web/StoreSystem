using System.Data;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using StoreManagement.Application;

internal sealed class SqlOperations(SqlConnection db, SqlTransaction tx)
{
    private static string Script(string name)
    {
        var assembly = typeof(SqlOperations).Assembly;
        using var stream = assembly.GetManifestResourceStream($"StoreManagement.API.Sql.{name}.sql")
            ?? throw new InvalidOperationException($"Missing SQL script {name}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static readonly string Schema = Script("Schema");
    private static readonly string Read = Script("Read");
    private static readonly string Write = Script("Write");

    public async Task EnsureSettings()
    {
        await using var cmd = new SqlCommand(Script("Settings"),db,tx);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task EnsureLots()
    {
        await using var cmd = new SqlCommand("""
            IF COL_LENGTH('dbo.WebPurchaseLines','Pack') IS NULL
                ALTER TABLE dbo.WebPurchaseLines ADD Pack int NOT NULL DEFAULT 1 CHECK(Pack BETWEEN 1 AND 10000),
                    Batch nvarchar(50), Expiry date, Remaining decimal(18,3) CHECK(Remaining>=0);
            IF OBJECT_ID('dbo.WebStockExits','U') IS NULL
                CREATE TABLE dbo.WebStockExits(Number int PRIMARY KEY, [At] datetimeoffset(7) NOT NULL,
                    ExitKind varchar(16) NOT NULL, Sku nvarchar(64) NOT NULL, Quantity decimal(18,3) NOT NULL,
                    [Value] decimal(19,2) NOT NULL, PurchaseNumber int, Note nvarchar(120), Cash decimal(19,2) NOT NULL);
            """,db,tx);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task Create()
    {
        await using var cmd = new SqlCommand(Schema, db, tx);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<Snapshot> Load(Snapshot snapshot)
    {
        await using(var settings = new SqlCommand("""
            SELECT ControlJson,ShopName,TaxRate FROM dbo.WebStore s JOIN dbo.WebSettings t ON s.Id=t.Id WHERE s.Id=1;
            SELECT Employee,Operation FROM dbo.WebEmployeeRestrictions ORDER BY Employee,Operation;
            """,db,tx))
        await using(var rows=await settings.ExecuteReaderAsync())
        {
            if(!await rows.ReadAsync()) throw new InvalidDataException("Missing settings");
            var ops=rows.IsDBNull(0)?new StoreOperations():JsonSerializer.Deserialize<StoreOperations>(rows.GetString(0))!;
            var profile=new StoreManagement.Domain.StoreProfile(rows.GetString(1),rows.GetDecimal(2));
            await rows.NextResultAsync();
            var denied=new List<(string Employee,string Operation)>();
            while(await rows.ReadAsync()) denied.Add((rows.GetString(0),rows.GetString(1)));
            snapshot=snapshot with {Operations=ops with {Profile=profile,Rules=denied.GroupBy(x=>x.Employee)
                .Select(g=>new StoreManagement.Domain.Restrictions(g.Key,g.Select(x=>x.Operation).ToArray())).ToArray()}};
        }
        await using var cmd = new SqlCommand(Read, db, tx);
        await using var reader = await cmd.ExecuteReaderAsync();
        async Task<T[]> Rows<T>()
        {
            await reader.ReadAsync();
            var rows = reader.IsDBNull(0) ? [] : JsonSerializer.Deserialize<T[]>(reader.GetString(0))!;
            await reader.NextResultAsync();
            return rows;
        }
        return snapshot with
        {
            Accounts = await Rows<CreditAccount>(),
            Purchases = await Rows<Purchase>(),
            StockCounts = await Rows<StockCount>(),
            Baskets = await Rows<HeldBasket>(),
            Shifts = await Rows<DemoShift>(), Exits = await Rows<StockExit>()
        };
    }

    public async Task Save(Snapshot? prior, Snapshot next, DemoSession.Employee[]? employees, IEnumerable<AuditEntry> events)
    {
        if(prior?.Operations != next.Operations)
        {
            var ops=next.Operations;
            await using var settings = new SqlCommand("""
                UPDATE dbo.WebStore SET ControlJson=@json WHERE Id=1;
                IF @shop IS NOT NULL UPDATE dbo.WebSettings SET ShopName=@shop,TaxRate=@rate WHERE Id=1;
                IF @rules IS NOT NULL
                BEGIN
                    DELETE FROM dbo.WebEmployeeRestrictions;
                    INSERT dbo.WebEmployeeRestrictions SELECT JSON_VALUE(r.value,'$.Employee'),a.value
                        FROM OPENJSON(@rules) r CROSS APPLY OPENJSON(r.value,'$.Blocked') a;
                END;
                """,db,tx);
            settings.Parameters.Add("@shop",SqlDbType.NVarChar,80).Value=prior?.Operations.Profile==ops.Profile?DBNull.Value:ops.Profile.Name;
            settings.Parameters.AddWithValue("@rate",ops.Profile.Rate);
            settings.Parameters.Add("@rules",SqlDbType.NVarChar,-1).Value=prior?.Operations.Rules==ops.Rules?DBNull.Value:JsonSerializer.Serialize(ops.Rules);
            settings.Parameters.Add("@json",SqlDbType.NVarChar,-1).Value=JsonSerializer.Serialize(new {
                ops.Warehouses,ops.Stock,ops.Transfers,ops.Periods,ops.TaxToDate
            });
            await settings.ExecuteNonQueryAsync();
        }
        await using var cmd = new SqlCommand(Write, db, tx);
        void Parameter(string key, object? value) =>
            cmd.Parameters.Add(key, SqlDbType.NVarChar, -1).Value = value is null ? DBNull.Value :
                JsonSerializer.Serialize(value);

        cmd.Parameters.Add("@version", SqlDbType.UniqueIdentifier).Value = next.Version;
        cmd.Parameters.AddWithValue("@sales", next.Sales);
        cmd.Parameters.AddWithValue("@opening", next.DemoOpening);
        Parameter("@employees", employees);
        Parameter("@events", events);
        Parameter("@baskets", ReferenceEquals(prior?.Baskets, next.Baskets) ? null : next.Baskets);
        var offset = prior?.Purchases.Length ?? 0;
        cmd.Parameters.Add("@offset", SqlDbType.Int).Value = offset;
        Parameter("@purchases", next.Purchases.Skip(offset));
        Parameter("@exits", next.Exits.Skip(prior?.Exits.Length ?? 0));
        Parameter("@lotChanges", next.Purchases.Take(offset)
            .Select((p,i) => (p,i)).Where(x => !ReferenceEquals(x.p,prior!.Purchases[x.i]))
            .SelectMany(x => x.p.Lines.Select((l,j) => new { PurchaseId=x.i+1, Position=j, l.Remaining })));
        Parameter("@counts", next.StockCounts.Skip(prior?.StockCounts.Length ?? 0));

        Parameter("@accounts", next.Accounts.Where(a => !ReferenceEquals(a, prior?.Accounts.ElementAtOrDefault(a.Id-1)))
            .Select(a =>
            {
                var old = prior?.Accounts.ElementAtOrDefault(a.Id-1);
                int entries = old?.Entries.Length ?? 0, limits = old?.LimitChanges.Length ?? 0;
                return new { a.Id, a.Name, a.Kind, a.CreditLimit, EntryOffset = entries, LimitOffset = limits,
                    Entries = a.Entries.Skip(entries), LimitChanges = a.LimitChanges.Skip(limits) };
            }));
        Parameter("@shifts", next.Shifts.Where(s => !ReferenceEquals(s, prior?.Shifts.ElementAtOrDefault(s.Number-1)))
            .Select(s =>
            {
                int offset = prior?.Shifts.ElementAtOrDefault(s.Number-1)?.Movements.Length ?? 0;
                return new { s.Number, s.Drawer, s.Opening, s.OpenedAt, s.ClosedAt, s.Counted,
                    MovementOffset = offset, Movements = s.Movements.Skip(offset) };
            }));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<DemoSession.Employee[]> Employees()
    {
        await using var cmd = new SqlCommand("SELECT [Name],[Role],[Hash],Active FROM dbo.WebEmployees ORDER BY Position",db,tx);
        await using var rows = await cmd.ExecuteReaderAsync();
        var staff = new List<DemoSession.Employee>();
        while (await rows.ReadAsync())
            staff.Add(new(rows.GetString(0),rows.GetString(1),rows.GetString(2),rows.GetBoolean(3)));
        return staff.ToArray();
    }

    public async Task<AuditEntry[]> Audit(int limit = 250)
    {
        await using var cmd = new SqlCommand("""
            SELECT e.Id,e.[At],e.Actor,e.Category,e.Title,e.Summary,e.Employee,d.Detail
            FROM (SELECT TOP (@limit) * FROM dbo.WebEvents ORDER BY Id DESC) e
            LEFT JOIN dbo.WebEventDetails d ON e.Id=d.EventId ORDER BY e.Id,d.Position
            """,db,tx);
        cmd.Parameters.AddWithValue("@limit",limit);
        await using var rows = await cmd.ExecuteReaderAsync();
        var entries = new List<AuditEntry>();
        var details = new List<string>();
        while (await rows.ReadAsync())
        {
            int id = rows.GetInt32(0);
            if (entries.Count == 0 || entries[^1].Id != id)
            {
                if (entries.Count > 0) entries[^1] = entries[^1] with { Details = details.ToArray() };
                details.Clear();
                entries.Add(new(id,rows.GetDateTimeOffset(1),rows.GetString(2),rows.GetString(3),
                    rows.GetString(4),rows.GetString(5),[],rows.IsDBNull(6) ? null : rows.GetString(6)));
            }
            if (!rows.IsDBNull(7)) details.Add(rows.GetString(7));
        }
        if (entries.Count > 0) entries[^1] = entries[^1] with { Details = details.ToArray() };
        return entries.ToArray();
    }
}
