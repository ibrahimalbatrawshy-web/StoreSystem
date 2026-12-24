namespace StoreManagement.Domain.Catalog;

// One volume break and one percentage offer per selling unit. Never stack discounts.
public sealed record SellingPlan(decimal? Wholesale = null, int Minimum = 2, int Discount = 0, DateOnly? Until = null)
{
    public static DateOnly Today => DateOnly.FromDateTime(
        TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "Egypt Standard Time"));

    public bool Valid(decimal retail) => Minimum is >= 1 and <= 1000000 && Discount is >= 0 and <= 99 &&
        (Wholesale is not decimal price || (price > 0 && price <= retail && decimal.Round(price,2) == price)) &&
        (Discount == 0 || Offer(retail) > 0);

    private decimal Offer(decimal retail) => decimal.Round(retail * (100 - Discount) / 100m, 2, MidpointRounding.AwayFromZero);

    public decimal Price(decimal retail, decimal quantity, DateOnly today)
    {
        var price = Wholesale is decimal bulk && quantity >= Minimum ? Math.Min(retail, bulk) : retail;
        return Discount > 0 && (Until == null || Until >= today) ? Math.Min(price, Offer(retail)) : price;
    }
}
