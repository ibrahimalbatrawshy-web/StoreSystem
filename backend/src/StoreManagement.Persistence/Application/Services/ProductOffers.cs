using Microsoft.EntityFrameworkCore;
using StoreManagement.Domain.Catalog;
using StoreManagement.Infrastructure.Persistence;
using StoreManagement.Persistence.Application.Interfaces;
using StoreManagement.Persistence.Application.DTOs;

namespace StoreManagement.Persistence.Application.Services;

public sealed partial class ProductService
{
    private static readonly TimeZoneInfo Cairo = TimeZoneInfo.FindSystemTimeZoneById("Egypt Standard Time");
    private static string OfferCode(long unit) => $"POS-{unit}";

    internal static async Task<Dictionary<long,SellingPlan>> PlansAsync(StoreDbContext db, long[] units)
    {
        var now = DateTime.UtcNow;
        var prices = await db.ProductUnitPrices.AsNoTracking().Where(p => units.Contains(p.ProductUnitId)
            && p.PriceType.Code == "WHOLESALE" && p.PriceType.IsActive && p.EffectiveFromUtc <= now
            && (p.EffectiveToUtc == null || p.EffectiveToUtc > now)).OrderByDescending(p => p.EffectiveFromUtc).ToListAsync();
        var codes = units.Select(OfferCode).ToArray();
        var offers = await db.DiscountRules.AsNoTracking().Where(d => codes.Contains(d.Code) && d.StartsAtUtc <= now)
            .ToDictionaryAsync(d => d.Code);
        var byUnit = prices.ToLookup(p => p.ProductUnitId);
        var result = new Dictionary<long,SellingPlan>();
        foreach (var id in units.Distinct())
        {
            var price = byUnit[id].FirstOrDefault();
            offers.TryGetValue(OfferCode(id), out var offer);
            if (price == null && offer == null) continue;
            result[id] = new(price?.UnitPrice, (int)(price?.MinimumQuantity ?? 2), (int)(offer?.Value ?? 0),
                offer?.EndsAtUtc is DateTime end ? DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(end.AddTicks(-1), Cairo)) : null);
        }
        return result;
    }

    public async Task<UnitOffer> OfferAsync(long productId)
    {
        await _auth.EnsureCurrentAsync(AppRole.Manager, nameof(OfferAsync));
        await using var db = await _dbFactory.CreateDbContextAsync();
        var unit = await db.ProductUnits.Include(u => u.Barcodes).SingleAsync(u => u.ProductId == productId && u.IsBaseUnit);
        return new(unit.Id, unit.DefaultRetailPrice ?? 0, (await PlansAsync(db,[unit.Id])).GetValueOrDefault(unit.Id) ?? new(),
            unit.Barcodes.FirstOrDefault(b => b.IsPrimary)?.Barcode,
            unit.Barcodes.Where(b => !b.IsPrimary).Select(b => b.Barcode).Order().ToArray(), unit.RowVersion);
    }

    public async Task SaveOfferAsync(UnitOffer original, SellingPlan plan, string[] aliases)
    {
        await _auth.EnsureCurrentAsync(AppRole.Manager, nameof(SaveOfferAsync));
        await using var db = await _dbFactory.CreateDbContextAsync();
        await using var tx = await CashDrawer.BeginPostingAsync(db, default);
        var product = await db.Products.Include(p => p.ProductUnits).ThenInclude(u => u.Barcodes)
            .SingleAsync(p => p.ProductUnits.Any(u => u.Id == original.Unit && u.IsBaseUnit));
        var unit = product.ProductUnits.Single(u => u.Id == original.Unit);
        if (!unit.RowVersion.SequenceEqual(original.Version)) throw new DbUpdateConcurrencyException();
        if (!plan.Valid(unit.DefaultRetailPrice ?? 0) || aliases.Length > 20 || aliases.Distinct().Count() != aliases.Length ||
            aliases.Any(c => c.Length is < 6 or > 20 || !c.All(char.IsAsciiDigit)) ||
            await db.ProductBarcodes.AnyAsync(b => aliases.Contains(b.Barcode) && (b.ProductUnitId != unit.Id || b.IsPrimary)) ||
            await db.Products.AnyAsync(p => aliases.Contains(p.SKU))) throw new ArgumentException();
        foreach (var b in unit.Barcodes.Where(b => !b.IsPrimary && !aliases.Contains(b.Barcode)).ToArray())
            db.ProductBarcodes.Remove(b);
        foreach (var code in aliases.Except(unit.Barcodes.Select(b => b.Barcode)).ToArray())
            product.AddBarcode(unit,code);
        var now = DateTime.UtcNow;
        var old = await db.ProductUnitPrices.Where(p => p.ProductUnitId == unit.Id &&
            p.PriceType.Code == "WHOLESALE" && p.EffectiveFromUtc <= now && p.EffectiveToUtc == null).ToListAsync();
        foreach (var price in old) db.Entry(price).Property(p => p.EffectiveToUtc).CurrentValue = now;
        if (plan.Wholesale is decimal bulk)
        {
            var kind = await db.PriceTypes.SingleAsync(t => t.Code == "WHOLESALE" && t.IsActive);
            db.ProductUnitPrices.Add(new ProductUnitPrice(unit,kind,bulk,now,minimumQuantity:plan.Minimum));
        }
        var key = OfferCode(unit.Id);
        var rule = await db.DiscountRules.SingleOrDefaultAsync(d => d.Code == key);
        if (plan.Discount == 0)
        {
            if (rule != null) db.DiscountRules.Remove(rule);
        }
        else
        {
            DateTime? until = plan.Until is DateOnly last ? TimeZoneInfo.ConvertTimeToUtc(last.AddDays(1).ToDateTime(TimeOnly.MinValue), Cairo) : null;
            if (until <= now && original.Plan.Until != plan.Until) throw new ArgumentException();
            if (rule == null) db.DiscountRules.Add(new DiscountRule(key,key,DiscountType.Percentage,plan.Discount,now,until));
            else
            {
                db.Entry(rule).Property(d => d.Value).CurrentValue = plan.Discount;
                db.Entry(rule).Property(d => d.EndsAtUtc).CurrentValue = until;
            }
        }
        db.Entry(unit).Property(u => u.ModifiedAtUtc).CurrentValue = now;
        db.AuditEntries.Add(new Domain.Audit.AuditEntry("Desktop","UpdateOffer",product.SKU,_auth.CurrentUserId));
        await db.SaveChangesAsync();
        if (tx != null) await tx.CommitAsync();
    }
}
