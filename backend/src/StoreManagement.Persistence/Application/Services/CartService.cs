using StoreManagement.Persistence.Application.DTOs;
using StoreManagement.Persistence.Application.Interfaces;
using StoreManagement.Persistence.Common;

namespace StoreManagement.Persistence.Application.Services;

public sealed class CartService : ICartService
{
    private readonly List<CartItemDto> _items = [];

    public IReadOnlyList<CartItemDto> Items => _items.AsReadOnly();
    public decimal Subtotal => _items.Sum(x => x.LineTotal);
    public decimal GrandTotal => Subtotal;

    public Result AddOrIncrement(CartItemDto item)
    {
        if (item.ProductId <= 0 || item.ProductUnitId <= 0)
            return Result.Failure("Invalid product or unit.", "VALIDATION_ERROR");
        if (item.Quantity <= 0)
            return Result.Failure("Quantity must be greater than zero.", "VALIDATION_ERROR");
        if (item.UnitPrice < 0)
            return Result.Failure("Unit price cannot be negative.", "VALIDATION_ERROR");

        var index = _items.FindIndex(x => x.ProductUnitId == item.ProductUnitId);
        if (index >= 0)
        {
            var existing = _items[index];
            _items[index] = existing with { Quantity = existing.Quantity + item.Quantity };
        }
        else
        {
            _items.Add(item);
        }

        return Result.Success();
    }

    public Result UpdateQuantity(long productUnitId, decimal newQuantity)
    {
        var index = _items.FindIndex(x => x.ProductUnitId == productUnitId);
        if (index < 0)
            return Result.Failure("Cart item not found.", "NOT_FOUND");

        if (newQuantity <= 0)
            _items.RemoveAt(index);
        else
            _items[index] = _items[index] with { Quantity = newQuantity };

        return Result.Success();
    }

    public Result RemoveItem(long productUnitId)
    {
        var removed = _items.RemoveAll(x => x.ProductUnitId == productUnitId);
        return removed > 0
            ? Result.Success()
            : Result.Failure("Cart item not found.", "NOT_FOUND");
    }

    public void Clear() => _items.Clear();

    public Result ValidateForCheckout(bool isCreditSale, long? customerId, bool isWalkInCustomer, decimal tenderAmount)
    {
        if (_items.Count == 0)
            return Result.Failure("Cart is empty.", "EMPTY_CART");

        if (isCreditSale && (!customerId.HasValue || isWalkInCustomer))
            return Result.Failure("Please select a registered customer (not Walk-in) for a credit sale.", "CREDIT_CUSTOMER_REQUIRED");

        if (!isCreditSale && tenderAmount < GrandTotal)
            return Result.Failure($"Tender amount ({tenderAmount:N2}) is less than grand total ({GrandTotal:N2}).", "INSUFFICIENT_TENDER");

        return Result.Success();
    }
}
