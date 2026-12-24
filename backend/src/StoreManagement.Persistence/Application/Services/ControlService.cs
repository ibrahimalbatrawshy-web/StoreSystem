using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StoreManagement.Domain;
using StoreManagement.Domain.Audit;
using StoreManagement.Domain.Cash;
using StoreManagement.Domain.Inventory;
using StoreManagement.Domain.Sales;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Application.Interfaces;

namespace StoreManagement.Persistence.Application.Services;

public record Depot(long Id,string Name);
public record StoreOverview(StoreProfile Profile,List<Depot> Warehouses,PeriodEnd[] Periods,long Revision,string[] Transfers);

// Immutable settings revisions share the existing transactional audit journal.
// EntityId identifies the policy subject, not the user making the change.
public sealed class ControlService(IDbContextFactory<StoreDbContext> factory,IAuthorizationService auth)
{
    private const string Journal="StoreControl";
    public bool Owner => auth.IsInRole(AppRole.Admin);
    private static IQueryable<AuditEntry> Events(StoreDbContext db) => db.AuditEntries.AsNoTracking()
        .Where(a=>a.EntityName==Journal).OrderByDescending(a=>a.Id);

    // An older Windows installation can still run before its operator applies Upgrade.
    private static async Task<bool> HasSettings(StoreDbContext db) => db.Database.IsSqlServer() &&
        await db.Database.SqlQueryRaw<int>("SELECT CASE WHEN OBJECT_ID('dbo.StoreSettings','U') IS NULL THEN 0 ELSE 1 END AS [Value]").SingleAsync()==1;

    internal static async Task<T?> LatestAsync<T>(StoreDbContext db,string action,string? subject=null) where T:class
    {
        if (action is "Profile" or "Rules" && await HasSettings(db))
        {
            if(action=="Profile")
            {
                var name=await db.Database.SqlQueryRaw<string>("SELECT ShopName AS [Value] FROM dbo.StoreSettings WHERE Id=1").SingleAsync();
                var rate=await db.Database.SqlQueryRaw<decimal>("SELECT TaxRate AS [Value] FROM dbo.StoreSettings WHERE Id=1").SingleAsync();
                return (T)(object)new StoreProfile(name,rate);
            }
            var userId=long.Parse(subject!);
            var denied=await db.Database.SqlQuery<string>($"SELECT Operation AS [Value] FROM Security.EmployeeRestrictions WHERE UserId={userId}").ToArrayAsync();
            return (T)(object)new Restrictions(subject!,denied);
        }
        var json=await Events(db).Where(a=>a.Action==action && a.EntityId==subject)
            .Select(a=>a.NewValuesJson).FirstOrDefaultAsync();
        return json==null?null:JsonSerializer.Deserialize<T>(json)??throw new InvalidDataException();
    }

    public async Task<StoreOverview> ReadAsync()
    {
        await auth.EnsureCurrentAsync(AppRole.Manager,nameof(ReadAsync));
        await using var db=await factory.CreateDbContextAsync();
        await using var tx=await CashDrawer.BeginPostingAsync(db,default);
        var revision=await Events(db).Select(a=>(long?)a.Id).FirstOrDefaultAsync()??0;
        var profile=await LatestAsync<StoreProfile>(db,"Profile")??new();
        var sites=await db.Warehouses.Where(w=>w.IsActive).OrderByDescending(w=>w.IsDefault).ThenBy(w=>w.Id)
            .Select(w=>new Depot(w.Id,w.NameAr??w.Name)).ToListAsync();
        var periods=await Events(db).Where(a=>a.Action=="Close").Select(a=>a.NewValuesJson).ToListAsync();
        var transfers=await Events(db).Where(a=>a.Action=="Transfer").Take(20).Select(a=>a.NewValuesJson).ToListAsync();
        if(tx!=null) await tx.CommitAsync();
        return new(profile,sites,periods.Select(p=>JsonSerializer.Deserialize<PeriodEnd>(p!)!).ToArray(),
            revision,transfers.Select(t=>JsonSerializer.Deserialize<string>(t!)!).ToArray());
    }

    private async Task SaveAsync(string action,long revision,Func<StoreDbContext,Task<object>> change,string? subject=null)
    {
        await auth.EnsureCurrentAsync(action=="Transfer"?AppRole.Manager:AppRole.Admin,action);
        await using var db=await factory.CreateDbContextAsync();
        await using var tx=await CashDrawer.BeginPostingAsync(db,default);
        if((await Events(db).Select(a=>(long?)a.Id).FirstOrDefaultAsync()??0)!=revision)
            throw new DbUpdateConcurrencyException();
        var payload=await change(db);
        if (payload is StoreProfile or Restrictions && await HasSettings(db))
        {
            if(payload is StoreProfile profile)
                await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.StoreSettings SET ShopName={profile.Name},TaxRate={profile.Rate} WHERE Id=1");
            if(payload is Restrictions restrictions)
            {
                var id=long.Parse(subject!);
                await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM Security.EmployeeRestrictions WHERE UserId={id}");
                foreach(var op in restrictions.Blocked.Distinct())
                    await db.Database.ExecuteSqlInterpolatedAsync($"INSERT Security.EmployeeRestrictions(UserId,Operation) VALUES({id},{op})");
            }
        }
        db.AuditEntries.Add(new AuditEntry(Journal,action,subject,auth.CurrentUserId,newValuesJson:JsonSerializer.Serialize(payload)));
        await db.SaveChangesAsync();
        if(tx!=null) await tx.CommitAsync();
    }

    public Task ProfileAsync(StoreProfile profile,long revision) =>
        SaveAsync("Profile",revision,_=>Task.FromResult<object>(profile.Valid()?profile:throw new ArgumentException()));

    public async Task<string[]> BlockedAsync(long id)
    {
        await auth.EnsureCurrentAsync(AppRole.Admin,nameof(BlockedAsync));
        await using var db=await factory.CreateDbContextAsync();
        return (await LatestAsync<Restrictions>(db,"Rules",id.ToString()))?.Blocked??[];
    }

    public Task RulesAsync(long id,string[] blocked,long revision) => SaveAsync("Rules",revision,async db=>
    {
        var user=await db.Users.Include(u=>u.UserRoles).ThenInclude(r=>r.Role).SingleAsync(u=>u.Id==id);
        var rules=new Restrictions(user.UserName,blocked);
        if(!rules.Valid() || id==1 || id==auth.CurrentUserId || user.UserRoles.Any(r=>r.Role.Code=="ADMIN"))
            throw new ArgumentException();
        return rules;
    },id.ToString());

    public Task AddAsync(string name,long revision) => SaveAsync("Warehouse",revision,async db=>
    {
        name=name.Trim();
        if(name.Length is <1 or >60 || name.Any(char.IsControl) ||
            await db.Warehouses.AnyAsync(w=>w.Name==name || w.NameAr==name)) throw new ArgumentException();
        db.Warehouses.Add(new Warehouse("WH-"+Guid.NewGuid().ToString("N")[..12],name,name));
        return name;
    });

    public async Task<List<ReceiptLot>> LotsAsync(long site)
    {
        await auth.EnsureCurrentAsync(AppRole.Manager,nameof(LotsAsync));
        await using var db=await factory.CreateDbContextAsync();
        return await LotService.ReadLots(db,site,null);
    }

    public Task TransferAsync(long from,long to,ReceiptLot selected,decimal qty,long revision) =>
        SaveAsync("Transfer",revision,async db=>
        {
            var sites=await db.Warehouses.Where(w=>w.IsActive && (w.Id==from || w.Id==to)).ToDictionaryAsync(w=>w.Id);
            if(sites.Count!=2 || qty<=0 || decimal.Round(qty,Math.Min(3,selected.Scale))!=qty) throw new ArgumentException();
            var lot=(await LotService.ReadLots(db,from,selected.ProductId)).SingleOrDefault(l=>l.LineId==selected.LineId);
            if(lot==null || !lot.Version.SequenceEqual(selected.Version) || qty>lot.Available) throw new DbUpdateConcurrencyException();
            var source=await db.StockBalances.SingleAsync(b=>b.WarehouseId==from && b.ProductId==lot.ProductId);
            if(qty>source.AvailableBase) throw new ArgumentException();
            var target=await db.StockBalances.SingleOrDefaultAsync(b=>b.WarehouseId==to && b.ProductId==lot.ProductId);
            if(target==null) db.StockBalances.Add(target=new StockBalance(to,lot.ProductId));
            var cost=source.AverageCostBase;
            var now=DateTime.UtcNow;
            foreach(var balance in new[]{source,target})
            {
                var delta=balance==source?-qty:qty;
                var before=balance.QuantityBase;
                balance.ApplyMovement(delta,cost,false,now);
                db.StockMovements.Add(new StockMovement(balance.WarehouseId,lot.ProductId,StockMovementType.Transfer,
                    delta,before,balance.QuantityBase,cost,balance==source?to:from,lot.LineId==0?null:lot.LineId));
            }
            return $"{now.ToLocalTime():yyyy-MM-dd HH:mm}  {sites[from].Name} → {sites[to].Name}  •  {lot.Sku} × {qty:0.###}  {lot.Batch}";
        });

    public Task CloseAsync(long revision) => SaveAsync("Close",revision,async db=>
    {
        if(await db.CashSessions.AnyAsync(s=>s.Status==CashSessionStatus.Open)) throw new InvalidOperationException("OpenShift");
        var prior=await LatestAsync<PeriodEnd>(db,"Close");
        var sales=await db.SalesInvoices.Where(i=>i.Status==SalesDocumentStatus.Posted || i.Status==SalesDocumentStatus.Returned)
            .Select(i=>new {i.Id,i.InvoiceNumber,i.GrandTotal}).ToListAsync();
        var refunds=await db.SalesReturns.Where(r=>r.Status==SalesDocumentStatus.Posted && r.OriginalSalesInvoiceId!=null)
            .GroupBy(r=>r.OriginalSalesInvoiceId!.Value).Select(g=>new {Id=g.Key,Total=g.Sum(r=>r.GrandTotal)}).ToDictionaryAsync(r=>r.Id,r=>r.Total);
        var profiles=await db.AuditEntries.Where(a=>a.EntityName=="Desktop" && a.Action=="Sale" && a.NewValuesJson!=null)
            .Select(a=>new {a.EntityId,a.NewValuesJson}).ToDictionaryAsync(a=>a.EntityId!,a=>a.NewValuesJson!);
        decimal net=0,tax=0;
        foreach(var invoice in sales)
        {
            var total=invoice.GrandTotal-refunds.GetValueOrDefault(invoice.Id);
            net+=total;
            if(profiles.TryGetValue(invoice.InvoiceNumber,out var json)) tax+=JsonSerializer.Deserialize<StoreProfile>(json)!.Included(total);
        }
        var carry=await db.Customers.Select(c=>new AccountCarry(c.NameAr??c.Name,false,c.OpeningBalance+
            (db.CustomerTransactions.Where(t=>t.CustomerId==c.Id).Sum(t=>(decimal?)(t.Debit-t.Credit))??0))).ToListAsync();
        foreach(var s in await db.Suppliers.Select(s=>new {s.Id,s.Name,s.NameAr}).ToListAsync())
            carry.Add(new(s.NameAr??s.Name,true,await PhaseOneWorkflow.GetSupplierBalanceAsync(db,s.Id,default)));
        return PeriodEnd.Close(prior,net,tax,carry.Where(c=>c.Balance!=0).ToArray());
    });
}
