using StoreManagement.Domain.Sales;
using StoreManagement.Domain.Catalog;

namespace StoreManagement.Persistence.Application.DTOs;

public sealed record UnitOffer(long Unit, decimal Retail, SellingPlan Plan, string? Primary, string[] Aliases, byte[] Version);

public sealed record ProductDto(
    long Id,
    string SKU,
    string Name,
    string? NameAr,
    long CategoryId,
    string CategoryName,
    long BaseUnitId,
    string BaseUnitName,
    long BaseProductUnitId,
    decimal DefaultPurchasePrice,
    decimal DefaultRetailPrice,
    decimal StockOnHand,
    bool IsActive, SellingPlan? Plan = null,int Scale=0);

public sealed record LookupDto(long Id, string Name, string? Code = null);

public sealed record CreateProductRequest(
    string SKU,
    string Name,
    long CategoryId,
    long BaseUnitId,
    string? Barcode = null,
    decimal PurchasePrice = 0m,
    decimal RetailPrice = 0m,
    string? NameAr = null);

public sealed record UpdateProductRequest(
    long Id,
    decimal? PurchasePrice,
    decimal? RetailPrice,
    bool? IsActive);

public sealed record CartItemDto(
    long ProductId,
    long ProductUnitId,
    string SKU,
    string ProductName,
    string UnitName,
    decimal Quantity,
    decimal UnitPrice)
{
    public int Scale {get;init;}
    public SellingPlan? Plan { get; init; }
    public decimal? Retail { get; init; }
    public CartItemDto Reprice(decimal quantity) => this with {
        Quantity = quantity, RecordedLineTotal = null,
        UnitPrice = Retail is decimal price ? Plan?.Price(price, quantity, SellingPlan.Today) ?? price : UnitPrice
    };
    public decimal? RecordedLineTotal { get; init; }
    public decimal LineTotal => RecordedLineTotal ?? decimal.Round(Quantity * UnitPrice, 2);
}

public sealed record PostSaleRequest(
    IReadOnlyList<CartItemDto> Items,
    long PaymentMethodId,
    decimal TenderAmount,
    long? CustomerId = null,
    string? InvoiceNumber = null, decimal CardPart = 0);

public sealed record PostedSaleDto(
    long InvoiceId,
    string InvoiceNumber,
    DateTime InvoiceDateUtc,
    decimal GrandTotal,
    decimal PaidTotal,
    decimal ChangeAmount,
    string? CustomerName,
    string PaymentMethodName,
    IReadOnlyList<CartItemDto> Items,
    string? Seller = null,Domain.StoreProfile? Profile = null);

public sealed record HeldSaleSummaryDto(
    long Id,
    string HoldNumber,
    DateTime HeldAtUtc,
    long? CustomerId,
    int ItemCount,
    decimal Total);

public sealed record ResumedSaleDto(
    string HoldNumber,
    long? CustomerId,
    IReadOnlyList<CartItemDto> Items);

public sealed record CustomerSummaryDto(
    long Id,
    string Code,
    string Name,
    string? Phone,
    string TypeName,
    string CreditTermsName,
    decimal CreditLimit,
    decimal Balance,
    bool IsWalkIn,
    bool IsActive);

public sealed record CreateCustomerRequest(
    string Code,
    string Name,
    long CustomerTypeId,
    long? CreditTermsId = null,
    decimal CreditLimit = 0m,
    string? Phone = null,
    string? Email = null,
    string? NameAr = null);

public sealed record StockBalanceDto(
    long WarehouseId,
    long ProductId,
    string SKU,
    string ProductName,
    string WarehouseName,
    decimal OnHand,
    decimal Reserved,
    decimal AverageCost,
    decimal TotalValue,
    decimal ReorderLevel);

public sealed record StockMovementDto(
    string ProductName,
    string MovementType,
    decimal Quantity,
    decimal Before,
    decimal After,
    decimal UnitCost,
    DateTime MovementAtUtc);

public sealed record DailyReportDto(
    DateTime ReportDateLocal,
    decimal TotalSales,
    int SalesCount,
    decimal CashSales,
    decimal CreditSales,
    decimal TotalExpenses,
    decimal NetCashFlow,
    decimal TotalCustomerReceivables,
    decimal TotalSupplierPayables,
    decimal TotalReturns = 0m);
