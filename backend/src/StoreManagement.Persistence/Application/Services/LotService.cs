using Microsoft.EntityFrameworkCore;
using StoreManagement.Domain.Audit;
using StoreManagement.Domain.Cash;
using StoreManagement.Domain.Inventory;
using StoreManagement.Domain.Purchasing;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Application.Interfaces;

namespace StoreManagement.Persistence.Application.Services;

public sealed record ReceiptLot(long ProductId, string Product, string Sku, long LineId, string Reference,
    string Supplier, string? Batch, DateTime? Expiry, decimal Pack, decimal Available, decimal Cost,
    decimal Due, int Scale, byte[] Version, decimal AverageCost)
{
    public bool Expired => Expiry?.Date < DateTime.Today;
    public bool Alert => Expiry?.Date <= DateTime.Today.AddDays(30);
    public decimal Value(decimal qty) => decimal.Round(qty * Cost / Pack, 2);
}

public sealed class LotService(IDbContextFactory<StoreDbContext> factory, IAuthorizationService auth)
{
    public async Task<List<ReceiptLot>> ReadAsync()
    {
        await auth.EnsureCurrentAsync(AppRole.Manager, nameof(ReadAsync));
        await using var db = await factory.CreateDbContextAsync();
        var warehouse = await db.Warehouses.SingleAsync(w => w.IsActive && w.IsDefault);
        return await ReadLots(db,warehouse.Id,null);
    }

    internal static async Task<decimal> ExpiredAsync(StoreDbContext db, long warehouse, long product)
    {
        var today = DateTime.Today;
        if (!await db.PurchaseInvoiceLines.AnyAsync(l => l.ProductId == product && l.ExpiryDate < today)) return 0;
        return (await ReadLots(db,warehouse,product)).Where(l=>l.Expired).Sum(l=>l.Available);
    }

    // Rebuild allocations in posting order, never from the current total alone.
    // Positive count variances and opening stock have no known batch.
    internal static async Task<List<ReceiptLot>> ReadLots(StoreDbContext db, long warehouse, long? product)
    {
        var balances = await (from b in db.StockBalances.AsNoTracking()
            join p in db.Products on b.ProductId equals p.Id
            where b.WarehouseId == warehouse && b.QuantityBase > 0 && (product == null || b.ProductId == product)
            select new { b.ProductId,b.QuantityBase,b.RowVersion,b.AverageCostBase,p.SKU,
                Name=p.NameAr ?? p.Name,p.BaseUnit.DecimalPlaces }).ToListAsync();
        var receipts = await (from l in db.PurchaseInvoiceLines.AsNoTracking()
            join i in db.PurchaseInvoices on l.PurchaseInvoiceId equals i.Id
            where i.Status == PurchaseDocumentStatus.Posted && (product == null || l.ProductId == product)
            select new {l.Id,l.ProductId,l.BatchNumber,l.ExpiryDate,l.UnitCost,l.ConversionToBaseSnapshot,
                i.InvoiceNumber,InvoiceId=i.Id, Supplier=i.Supplier.NameAr ?? i.Supplier.Name}).ToDictionaryAsync(l=>l.Id);
        var dues = await db.SupplierDues().ToDictionaryAsync(i=>i.Id,i=>Math.Max(0,i.GrandTotal-i.PaidTotal));
        var moves = (await db.StockMovements.AsNoTracking().Where(m=>m.WarehouseId==warehouse &&
            (product==null || m.ProductId==product)).OrderBy(m=>m.Id).ToListAsync()).ToLookup(m=>m.ProductId);
        var returns = await db.SalesReturns.Where(r=>r.WarehouseId==warehouse).ToDictionaryAsync(r=>r.Id,r=>r.OriginalSalesInvoiceId);
        var refunds = await db.PurchaseReturns.Where(r=>r.WarehouseId==warehouse).ToDictionaryAsync(r=>r.Id,r=>r.ReturnNumber);
        var adjustments = await db.StockAdjustmentLines.Where(l=>l.Reason!=null && l.Reason.StartsWith("LOT:"))
            .ToDictionaryAsync(l=>l.Id,l=>l.Reason!);
        var result = new List<ReceiptLot>();
        foreach(var b in balances)
        {
            var lots = new Dictionary<long,decimal>();
            var sold = new Dictionary<long,List<(long Id,decimal Qty)>>();
            foreach(var m in moves[b.ProductId])
            {
                if(m.MovementType==StockMovementType.Transfer)
                {
                    if(m.SourceLineId is long moved && receipts.ContainsKey(moved))
                        lots[moved]=lots.GetValueOrDefault(moved)+m.QuantityBase;
                    continue;
                }
                if(m.MovementType==StockMovementType.PurchaseReceipt && m.SourceLineId is long line &&
                   receipts.TryGetValue(line,out var receipt) && receipt.InvoiceId==m.SourceDocumentId && receipt.ProductId==b.ProductId)
                {
                    lots[line]=m.QuantityBase;
                    continue;
                }
                if(m.MovementType==StockMovementType.SalesReturn &&
                    returns.GetValueOrDefault(m.SourceDocumentId) is long original && sold.TryGetValue(original,out var parts))
                {
                    var add=m.QuantityBase;
                    for(var i=0;i<parts.Count && add>0;i++)
                    {
                        var part=parts[i];
                        var qty=Math.Min(add,part.Qty);
                        lots[part.Id]+=qty;
                        parts[i]=(part.Id,part.Qty-qty);
                        add-=qty;
                    }
                    continue;
                }
                if(m.QuantityBase>=0) continue;
                // Single-line return numbers retain the exact purchase line, even for repeated SKUs.
                if(m.MovementType==StockMovementType.PurchaseReturn && refunds.TryGetValue(m.SourceDocumentId,out var number)
                    && number.StartsWith("PR-") && long.TryParse(number.Split('-')[1],out var source) && lots.ContainsKey(source))
                {
                    lots[source]+=m.QuantityBase;
                    continue;
                }
                if(m.MovementType==StockMovementType.Adjustment && adjustments.TryGetValue(m.SourceLineId??0,out var tag)
                    && long.TryParse(tag[4..],out var target))
                {
                    if(target>0 && lots.ContainsKey(target)) lots[target]+=m.QuantityBase;
                    continue;
                }
                var remove=-m.QuantityBase;
                var sale=m.MovementType==StockMovementType.Sale;
                foreach(var id in lots.Keys.Where(id=>lots[id]>0).OrderBy(id=>receipts[id].ExpiryDate??DateTime.MaxValue).ThenBy(id=>id).ToArray())
                {
                    if(sale && receipts[id].ExpiryDate?.Date < m.MovementAtUtc.ToLocalTime().Date) continue;
                    var qty=Math.Min(lots[id],remove);
                    lots[id]-=qty;
                    if(sale)
                    {
                        if(!sold.TryGetValue(m.SourceDocumentId,out var used)) sold[m.SourceDocumentId]=used=[];
                        used.Add((id,qty));
                    }
                    remove-=qty;
                    if(remove==0) break;
                }
            }
            var unknown=b.QuantityBase-lots.Values.Sum();
            foreach(var (id,qty) in lots.Where(x=>x.Value>0))
            {
                var l=receipts[id];
                result.Add(new(b.ProductId,b.Name,b.SKU,id,l.InvoiceNumber,l.Supplier,l.BatchNumber,l.ExpiryDate,
                    l.ConversionToBaseSnapshot,qty,l.UnitCost,dues[l.InvoiceId],b.DecimalPlaces,b.RowVersion,b.AverageCostBase));
            }
            if(unknown>0) result.Add(new(b.ProductId,b.Name,b.SKU,0,"—","—",null,null,1,unknown,b.AverageCostBase,0,b.DecimalPlaces,b.RowVersion,b.AverageCostBase));
        }
        return result.OrderBy(x=>x.Expiry??DateTime.MaxValue).ThenBy(x=>x.Sku).ToList();
    }

    public async Task PostAsync(ReceiptLot selected, decimal qty, StockAdjustmentReason? reason, string note)
    {
        await auth.EnsureCurrentAsync(AppRole.Manager,nameof(PostAsync));
        await using var db=await factory.CreateDbContextAsync();
        await using var tx=await CashDrawer.BeginPostingAsync(db,default);
        var warehouse=await db.Warehouses.SingleAsync(w=>w.IsActive && w.IsDefault);
        var balance=await db.StockBalances.SingleAsync(b=>b.ProductId==selected.ProductId && b.WarehouseId==warehouse.Id);
        var lot=(await ReadLots(db,warehouse.Id,selected.ProductId)).SingleOrDefault(l=>l.LineId==selected.LineId);
        if(lot==null || !balance.RowVersion.SequenceEqual(selected.Version) || lot.Due!=selected.Due ||
            lot.Available!=selected.Available || lot.Pack!=selected.Pack || lot.Cost!=selected.Cost)
            throw new DbUpdateConcurrencyException();
        if(qty<=0 || qty>lot.Available || qty>balance.AvailableBase || decimal.Round(qty,Math.Min(3,lot.Scale))!=qty ||
            note.Length>200) throw new ArgumentException("Quantity");
        var now=DateTime.UtcNow;
        long docId,lineId;
        var type=StockMovementType.Adjustment;
        var cost=balance.AverageCostBase;
        if(reason is StockAdjustmentReason kind)
        {
            if(kind is not (StockAdjustmentReason.Damage or StockAdjustmentReason.Expiry or StockAdjustmentReason.Loss))
                throw new ArgumentException("Reason");
            var doc=new StockAdjustmentDocument($"ADJ-{Guid.NewGuid():N}",warehouse.Id,kind,note);
            doc.AddLine(lot.ProductId,-qty,cost,$"LOT:{lot.LineId}");
            doc.Post();
            db.StockAdjustmentDocuments.Add(doc);
            db.AuditEntries.Add(new AuditEntry("Desktop","WriteOff",doc.DocumentNumber,auth.CurrentUserId));
            await db.SaveChangesAsync();
            docId=doc.Id; lineId=doc.Lines.Single().Id;
        }
        else
        {
            var line=await db.PurchaseInvoiceLines.SingleAsync(l=>l.Id==lot.LineId);
            var invoice=await db.PurchaseInvoices.Include(i=>i.Supplier).SingleAsync(i=>i.Id==line.PurchaseInvoiceId);
            if(line.DiscountAmount!=0 || line.TaxAmount!=0 || decimal.Round(qty/lot.Pack,3)*lot.Pack!=qty ||
                decimal.Round(qty * line.UnitCost / lot.Pack,2) != qty * line.UnitCost / lot.Pack ||
                (lot.Pack>1 && qty%lot.Pack!=0)) throw new ArgumentException("Pack");
            var number=$"PR-{line.Id}-{Guid.NewGuid():N}";
            if (number.Length>50) number=number[..50];
            var doc=new PurchaseReturn(number,invoice.Supplier,warehouse.Id,invoice);
            doc.AddLine(line.ProductId,line.ProductUnitId,qty/lot.Pack,qty,line.UnitCost,0,ReturnCondition.SupplierReturn);
            doc.Post();
            var credit=Math.Min(doc.GrandTotal,lot.Due);
            var cash=doc.GrandTotal-credit;
            var shift=cash>0 ? await CashDrawer.OpenSessions(db).SingleOrDefaultAsync() : null;
            if(cash>0 && shift==null) throw new InvalidOperationException("ReceiptShift");
            var debt=await PhaseOneWorkflow.GetSupplierBalanceAsync(db,invoice.SupplierId,default);
            db.PurchaseReturns.Add(doc);
            db.AuditEntries.Add(new AuditEntry("Desktop","SupplierReturn",number,auth.CurrentUserId));
            await db.SaveChangesAsync();
            docId=doc.Id; lineId=doc.Lines.Single().Id;
            type=StockMovementType.PurchaseReturn;
            cost=line.UnitCost/lot.Pack;
            db.SupplierTransactions.Add(new SupplierTransaction(invoice.SupplierId,SupplierTransactionType.PurchaseReturn,
                3,docId,credit,0,debt-credit,now));
            if(shift!=null) db.CashTransactions.Add(new CashTransaction(shift.Id,CashTransactionType.Adjustment,
                CashDirection.In,cash,now,31,docId,number));
        }
        var before=balance.QuantityBase;
        balance.ApplyMovement(-qty,cost,false,now);
        db.StockMovements.Add(new StockMovement(warehouse.Id,lot.ProductId,type,-qty,before,balance.QuantityBase,cost,docId,lineId));
        await db.SaveChangesAsync();
        if(tx!=null) await tx.CommitAsync();
    }
}
