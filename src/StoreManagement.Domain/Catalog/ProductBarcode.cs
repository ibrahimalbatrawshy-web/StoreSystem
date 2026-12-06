namespace StoreManagement.Domain.Catalog;

public sealed class ProductBarcode : Entity
{
    private ProductBarcode() { }

    internal ProductBarcode(ProductUnit productUnit, string barcode, BarcodeType barcodeType, bool isPrimary)
    {
        ProductUnit = productUnit;
        Barcode = Require(barcode, nameof(barcode), 50);
        BarcodeType = barcodeType;
        IsPrimary = isPrimary;
    }

    public long ProductUnitId { get; private set; }
    public ProductUnit ProductUnit { get; private set; } = null!;
    public string Barcode { get; private set; } = null!;
    public BarcodeType BarcodeType { get; private set; }
    public bool IsPrimary { get; private set; }

    private static string Require(string value, string parameter, int maxLength) =>
        string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("Value is required.", parameter) :
        value.Trim().Length > maxLength ? throw new ArgumentException($"Value cannot exceed {maxLength} characters.", parameter) : value.Trim();
}
