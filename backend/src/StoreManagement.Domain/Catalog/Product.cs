namespace StoreManagement.Domain.Catalog;

public sealed class Product : Entity
{
    private Product() { }

    public Product(string sku, string name, Category category, Unit baseUnit, ProductType productType = ProductType.Stocked, Brand? brand = null)
    {
        SKU = Require(sku, nameof(sku), 50);
        Name = Require(name, nameof(name), 200);
        Category = category ?? throw new ArgumentNullException(nameof(category));
        BaseUnit = baseUnit ?? throw new ArgumentNullException(nameof(baseUnit));
        if (!baseUnit.IsBaseUnitAllowed) throw new ArgumentException("The unit cannot be used as a base unit.", nameof(baseUnit));
        ProductType = productType;
        Brand = brand;
        AddUnit(baseUnit, 1m, true);
    }

    public string SKU { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? NameAr { get; private set; }
    public long CategoryId { get; private set; }
    public Category Category { get; private set; } = null!;
    public long? BrandId { get; private set; }
    public Brand? Brand { get; private set; }
    public long BaseUnitId { get; private set; }
    public Unit BaseUnit { get; private set; } = null!;
    public ProductType ProductType { get; private set; }
    public bool TrackInventory { get; private set; } = true;
    public bool AllowNegativeStock { get; private set; }
    public decimal ReorderLevelBaseQuantity { get; private set; }
    public ICollection<ProductUnit> ProductUnits { get; } = new List<ProductUnit>();

    public ProductUnit AddUnit(Unit unit, decimal conversionToBase, bool isBaseUnit = false)
    {
        ArgumentNullException.ThrowIfNull(unit);
        if (conversionToBase <= 0) throw new ArgumentOutOfRangeException(nameof(conversionToBase));
        if (isBaseUnit && ProductUnits.Any(x => x.IsBaseUnit)) throw new InvalidOperationException("A product can have only one base unit.");
        if (isBaseUnit && unit != BaseUnit) throw new InvalidOperationException("The product base unit must match the product's BaseUnit.");
        if (ProductUnits.Any(x => x.UnitId == unit.Id && unit.Id != 0 || x.Unit == unit)) throw new InvalidOperationException("The unit is already assigned to this product.");
        var productUnit = new ProductUnit(this, unit, conversionToBase, isBaseUnit);
        ProductUnits.Add(productUnit);
        return productUnit;
    }

    public ProductBarcode AddBarcode(ProductUnit productUnit, string barcode, BarcodeType barcodeType = BarcodeType.Other, bool isPrimary = false)
    {
        ArgumentNullException.ThrowIfNull(productUnit);
        if (!ProductUnits.Contains(productUnit)) throw new InvalidOperationException("The product unit does not belong to this product.");
        if (ProductUnits.SelectMany(x => x.Barcodes).Any(x => x.Barcode == barcode.Trim())) throw new InvalidOperationException("The barcode is already assigned.");
        if (isPrimary && productUnit.Barcodes.Any(x => x.IsPrimary)) throw new InvalidOperationException("The product unit already has a primary barcode.");
        var result = new ProductBarcode(productUnit, barcode, barcodeType, isPrimary);
        productUnit.Barcodes.Add(result);
        return result;
    }

    private static string Require(string value, string parameter, int maxLength) =>
        string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("Value is required.", parameter) :
        value.Trim().Length > maxLength ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter) : value.Trim();
}
