namespace StoreManagement.Domain.Catalog;

public sealed class ProductUnit : Entity
{
    private ProductUnit() { }

    internal ProductUnit(Product product, Unit unit, decimal conversionToBase, bool isBaseUnit)
    {
        Product = product;
        Unit = unit;
        ConversionToBase = conversionToBase;
        IsBaseUnit = isBaseUnit;
    }

    public ProductUnit(Product product, Unit unit, decimal conversionToBase)
        : this(product, unit, conversionToBase, false) { }

    public long ProductId { get; private set; }
    public Product Product { get; private set; } = null!;
    public long UnitId { get; private set; }
    public Unit Unit { get; private set; } = null!;
    public decimal ConversionToBase { get; private set; }
    public bool IsBaseUnit { get; private set; }
    public bool IsPurchaseUnit { get; private set; } = true;
    public bool IsSaleUnit { get; private set; } = true;
    public decimal? DefaultPurchasePrice { get; private set; }
    public decimal? DefaultRetailPrice { get; private set; }
    public decimal MinimumSaleQuantity { get; private set; } = 1m;
    public ICollection<ProductBarcode> Barcodes { get; } = new List<ProductBarcode>();
    public ICollection<ProductUnitPrice> Prices { get; } = new List<ProductUnitPrice>();

    public decimal ToBaseQuantity(decimal quantity)
    {
        if (quantity < 0) throw new ArgumentOutOfRangeException(nameof(quantity));
        return quantity * ConversionToBase;
    }

    public void SetDefaultPrices(decimal? defaultPurchasePrice, decimal? defaultRetailPrice)
    {
        if (defaultPurchasePrice is < 0) throw new ArgumentOutOfRangeException(nameof(defaultPurchasePrice));
        if (defaultRetailPrice is < 0) throw new ArgumentOutOfRangeException(nameof(defaultRetailPrice));
        DefaultPurchasePrice = defaultPurchasePrice;
        DefaultRetailPrice = defaultRetailPrice;
    }
}
