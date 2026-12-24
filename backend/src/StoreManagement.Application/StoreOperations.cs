using StoreManagement.Domain;
namespace StoreManagement.Application;

public record StoreCommand(Guid Version,string Control,string? Name=null,decimal Rate=0,string[]? Blocked=null,
    string? Sku=null,int From=0,int To=0,decimal Quantity=0);
public record BinStock(int Warehouse,string Sku,int? Receipt,decimal Quantity);
public record Transfer(int From,int To,string Sku,decimal Quantity,DateTimeOffset At,string? By);
public record StoreOperations
{
    public StoreProfile Profile {get;init;} = new();
    public Restrictions[] Rules {get;init;} = [];
    public string[] Warehouses {get;init;} = ["الرئيسي"];
    public BinStock[] Stock {get;init;} = [];
    public Transfer[] Transfers {get;init;} = [];
    public PeriodEnd[] Periods {get;init;} = [];
    public decimal TaxToDate {get;init;}
}

public sealed partial class DemoStore
{
    public Snapshot? Configure(StoreCommand input,string? actor)
    {
        lock(gate)
        {
            if(input.Version!=state.Version) return null;
            var ops=state.Operations;
            var name=input.Name?.Trim()??"";
            switch(input.Control)
            {
                case "profile":
                    var profile=new StoreProfile(name,input.Rate);
                    if(!profile.Valid()) return null;
                    ops=ops with {Profile=profile};
                    break;
                case "rules":
                    var rule=new Restrictions(name,input.Blocked??[]);
                    if(!rule.Valid() || input.Blocked==null || name.Length==0) return null;
                    ops=ops with {Rules=ops.Rules.Where(r=>r.Employee!=name).Append(rule).Where(r=>r.Blocked.Length>0).ToArray()};
                    break;
                case "warehouse":
                    if(name.Length is <1 or >60 || name.Any(char.IsControl) || ops.Warehouses.Length>=100 ||
                        ops.Warehouses.Contains(name,StringComparer.OrdinalIgnoreCase)) return null;
                    ops=ops with {Warehouses=[..ops.Warehouses,name]};
                    break;
                case "close":
                    if(state.Shifts.Any(s=>s.ClosedAt==null)) return null;
                    var carry=state.Accounts.Select(a=>new AccountCarry(a.Name,a.Kind=="supplier",a.Balance)).ToArray();
                    var end=PeriodEnd.Close(ops.Periods.LastOrDefault(),state.Sales,ops.TaxToDate,carry);
                    ops=ops with {Periods=[..ops.Periods,end]};
                    break;
                case "transfer": return Move(input,actor);
                default: return null;
            }
            return state=state with {Version=Guid.NewGuid(),Operations=ops};
        }
    }

    private Snapshot? Move(StoreCommand input,string? actor)
    {
        var ops=state.Operations;
        var item=state.Items.SingleOrDefault(i=>i.Sku==input.Sku && !i.Archived);
        var qty=input.Quantity;
        if(item==null || input.From==input.To || Math.Min(input.From,input.To)<0 ||
            Math.Max(input.From,input.To)>=ops.Warehouses.Length || qty<=0 ||
            decimal.Round(qty,item.Unit=="KG"?3:0)!=qty) return null;
        var lots=state.Purchases.ToArray();
        var bins=ops.Stock.ToList();
        var parts=new List<BinStock>();
        if(input.From==0)
        {
            var used=new List<LotUse>();
            if(qty>item.Stock || !Consume(lots,item,qty,false,used)) return null;
            parts.AddRange(used.Select(u=>new BinStock(input.To,item.Sku,u.Index,u.Quantity)));
            var loose=qty-used.Sum(u=>u.Quantity);
            if(loose>0) parts.Add(new(input.To,item.Sku,null,loose));
        }
        else
        {
            var left=qty;
            foreach(var bin in bins.Where(b=>b.Warehouse==input.From && b.Sku==item.Sku)
                .OrderBy(b=>b.Receipt is int ix ? lots[ix].Lines.Single(l=>l.Sku==item.Sku).Expiry??DateOnly.MaxValue : DateOnly.MaxValue).ToArray())
            {
                var take=Math.Min(left,bin.Quantity);
                bins.Remove(bin);
                if(bin.Quantity>take) bins.Add(bin with {Quantity=bin.Quantity-take});
                parts.Add(bin with {Warehouse=input.To,Quantity=take});
                left-=take;
                if(left==0) break;
            }
            if(left>0) return null;
        }
        foreach(var part in parts)
        {
            if(input.To!=0) bins.Add(part);
            else if(part.Receipt is int index)
                Take(lots,index,lots[index].Lines.Single(l=>l.Sku==item.Sku),-part.Quantity);
        }
        var stock=bins.GroupBy(b=>(b.Warehouse,b.Sku,b.Receipt))
            .Select(g=>g.First() with {Quantity=g.Sum(b=>b.Quantity)}).ToArray();
        var move=new Transfer(input.From,input.To,item.Sku,qty,DateTimeOffset.UtcNow,actor);
        var delta=input.From==0?-qty:input.To==0?qty:0;
        return state=state with {Version=Guid.NewGuid(),Purchases=lots,
            Items=state.Items.Select(i=>i==item?item with {Stock=i.Stock+delta}:i).ToArray(),
            Operations=ops with {Stock=stock,Transfers=[..ops.Transfers,move]}};
    }
}
