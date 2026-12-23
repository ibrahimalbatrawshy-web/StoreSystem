using StoreManagement.Persistence.Application.DTOs;
using StoreManagement.Persistence.Application.Services;
using Xunit;

namespace StoreManagement.Persistence.Tests;

public sealed class CartServiceTests
{
    [Fact]
    public void AddUpdateRemoveAndValidate_ShouldCalculateTotalsCorrectly()
    {
        var cart = new CartService();

        var add1 = cart.AddOrIncrement(new CartItemDto(1, 10, "EG-1", "Milk", "Piece", 2m, 25m));
        var add2 = cart.AddOrIncrement(new CartItemDto(1, 10, "EG-1", "Milk", "Piece", 1m, 25m));
        Assert.True(add1.IsSuccess);
        Assert.True(add2.IsSuccess);
        Assert.Single(cart.Items);
        Assert.Equal(75m, cart.GrandTotal);

        var upd = cart.UpdateQuantity(10, 4m);
        Assert.True(upd.IsSuccess);
        Assert.Equal(100m, cart.GrandTotal);

        var invalidCredit = cart.ValidateForCheckout(isCreditSale: true, customerId: 1, isWalkInCustomer: true, tenderAmount: 0m);
        Assert.True(invalidCredit.IsFailure);
        Assert.Equal("CREDIT_CUSTOMER_REQUIRED", invalidCredit.ErrorCode);

        var invalidCash = cart.ValidateForCheckout(isCreditSale: false, customerId: null, isWalkInCustomer: true, tenderAmount: 50m);
        Assert.True(invalidCash.IsFailure);
        Assert.Equal("INSUFFICIENT_TENDER", invalidCash.ErrorCode);

        var validCash = cart.ValidateForCheckout(isCreditSale: false, customerId: null, isWalkInCustomer: true, tenderAmount: 100m);
        Assert.True(validCash.IsSuccess);

        var rem = cart.RemoveItem(10);
        Assert.True(rem.IsSuccess);
        Assert.Empty(cart.Items);
    }
}
