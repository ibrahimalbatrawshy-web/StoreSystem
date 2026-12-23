namespace StoreManagement.Domain.Catalog;

public sealed class ProductUnitPrice : Entity
{
    private ProductUnitPrice() { }

    public ProductUnitPrice(ProductUnit productUnit, PriceType priceType, decimal unitPrice, DateTime effectiveFromUtc, DateTime? effectiveToUtc = null, decimal? costPrice = null, decimal minimumQuantity = 1m)
    {
        if (unitPrice < 0) throw new ArgumentOutOfRangeException(nameof(unitPrice));
        if (costPrice is < 0) throw new ArgumentOutOfRangeException(nameof(costPrice));
        if (minimumQuantity <= 0) throw new ArgumentOutOfRangeException(nameof(minimumQuantity));
        if (effectiveToUtc.HasValue && effectiveToUtc <= effectiveFromUtc) throw new ArgumentException("The end must be after the start.", nameof(effectiveToUtc));
        ProductUnit = productUnit ?? throw new ArgumentNullException(nameof(productUnit));
        PriceType = priceType ?? throw new ArgumentNullException(nameof(priceType));
        UnitPrice = unitPrice;
        CostPrice = costPrice;
        EffectiveFromUtc = effectiveFromUtc;
        EffectiveToUtc = effectiveToUtc;
        MinimumQuantity = minimumQuantity;
    }

    public long ProductUnitId { get; private set; }
    public ProductUnit ProductUnit { get; private set; } = null!;
    public long PriceTypeId { get; private set; }
    public PriceType PriceType { get; private set; } = null!;
    public decimal UnitPrice { get; private set; }
    public decimal? CostPrice { get; private set; }
    public DateTime EffectiveFromUtc { get; private set; }
    public DateTime? EffectiveToUtc { get; private set; }
    public decimal MinimumQuantity { get; private set; }

    public bool IsEffectiveAt(DateTime utcDate) => EffectiveFromUtc <= utcDate && (!EffectiveToUtc.HasValue || utcDate < EffectiveToUtc.Value);
}
