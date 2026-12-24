using StoreManagement.Domain.Sales;
using StoreManagement.Persistence.Application.DTOs;
using StoreManagement.Persistence.Common;

namespace StoreManagement.Persistence.Application.Interfaces;

public interface IProductService
{
    Task<UnitOffer> OfferAsync(long productId);
    Task SaveOfferAsync(UnitOffer original, Domain.Catalog.SellingPlan plan, string[] aliases);
    Task<Result<IReadOnlyList<ProductDto>>> GetProductsAsync(string? search = null, int? take = 100, bool isArabic = true);
    Task<Result<ProductDto>> GetProductByIdAsync(long id, bool isArabic = true);
    Task<Result<ProductDto?>> FindByBarcodeOrSkuAsync(string term, bool isArabic = true);
    Task<Result<IReadOnlyList<LookupDto>>> GetCategoriesCachedAsync(bool isArabic = true, bool forceRefresh = false);
    Task<Result<IReadOnlyList<LookupDto>>> GetUnitsCachedAsync(bool isArabic = true, bool forceRefresh = false);
    Task<Result<long>> CreateProductAsync(CreateProductRequest request);
    Task<Result> UpdateProductAsync(UpdateProductRequest request);
    Task<Result> DeleteProductAsync(long id);
}

public interface ICartService
{
    IReadOnlyList<CartItemDto> Items { get; }
    decimal Subtotal { get; }
    decimal GrandTotal { get; }
    Result AddOrIncrement(CartItemDto item);
    Result UpdateQuantity(long productUnitId, decimal newQuantity);
    Result RemoveItem(long productUnitId);
    void Clear();
    Result ValidateForCheckout(bool isCreditSale, long? customerId, bool isWalkInCustomer, decimal tenderAmount);
}

public interface ISalesService
{
    Task<Result<PostedSaleDto>> PostSaleAsync(PostSaleRequest request, CancellationToken ct = default);
    Task<Result<string>> HoldSaleAsync(IReadOnlyList<CartItemDto> items, long? customerId, CancellationToken ct = default);
    Task<Result<IReadOnlyList<HeldSaleSummaryDto>>> GetHeldSalesAsync(CancellationToken ct = default);
    Task<Result<ResumedSaleDto>> ResumeHeldSaleAsync(long heldSaleId, CancellationToken ct = default);
    Task<Result<PostedSaleDto>> GetSaleDetailsAsync(long invoiceId, CancellationToken ct = default, bool isArabic = false);
}

public interface ICustomerService
{
    Task<Result<IReadOnlyList<CustomerSummaryDto>>> GetCustomersAsync(bool isArabic = true);
    Task<Result<decimal>> GetCustomerBalanceAsync(long customerId);
    Task<Result<long>> CreateCustomerAsync(CreateCustomerRequest request);
}

public interface IInventoryService
{
    Task<Result<IReadOnlyList<StockBalanceDto>>> GetBalancesAsync(long? warehouseId = null);
    Task<Result<IReadOnlyList<StockMovementDto>>> GetRecentMovementsAsync(int take = 50);
    Task<Result<decimal>> GetTotalInventoryValueAsync();
    Task<Result<IReadOnlyList<StockBalanceDto>>> GetLowStockItemsAsync(bool isArabic = false);
    Task<Result<IReadOnlyList<LookupDto>>> GetWarehousesCachedAsync(bool forceRefresh = false);
}

public enum AppRole
{
    SignedOut = 0,
    Cashier = 1,
    Supervisor = 2,
    Manager = 3,
    Admin = 4
}

public interface IAuthorizationService
{
    string CurrentUserName { get; }
    AppRole CurrentRole { get; }
    long CurrentUserId { get; }
    bool IsInRole(AppRole minimumRole);
    void EnsureRole(AppRole minimumRole, string actionName);
    Task EnsureCurrentAsync(AppRole minimumRole, string actionName)
    {
        EnsureRole(minimumRole, actionName);
        return Task.CompletedTask;
    }
}

public interface IReportService
{
    Task<Result<DailyReportDto>> GetDailyReportAsync(DateTime localDate);
}
