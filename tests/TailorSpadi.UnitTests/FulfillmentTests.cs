using TailorSpadi.Domain.Commerce;

namespace TailorSpadi.UnitTests;

public sealed class FulfillmentTests
{
    [Fact]
    public void ChangingAnUnusedOfferKeepsOnlyDispatchedFees()
    {
        var order = new ShopOrder { Total = 50000, Quantity = 2 };
        var changes = new OrderChanges();
        var state = new Fulfillment { Method = "Delivery", Delivery = true, Address = "Park Road", Fee = 5000, Approval = "Awaiting approval" };
        changes.Fulfillment = state;
        state.UpdateTotal(order);
        Assert.False(state.CanDispatch);
        Assert.Equal(50000, order.Total);
        state.Approval = "Approved";
        state.UpdateTotal(order);
        Assert.Equal(55000, order.Total);
        state.Release(order, changes, new(Guid.NewGuid(), [0], DateTime.UtcNow, "Dispatched", 5000, state.Address));
        Assert.True(changes.Blocked(0));
        Assert.False(changes.Blocked(1));
        Assert.False(state.CanDispatch);
        state.Fee = 3000;
        state.Approval = "Agreed externally";
        state.UpdateTotal(order);
        Assert.Equal(58000, order.Total);
        state.ClearOffer(order);
        Assert.Equal(55000, order.Total);
        Assert.Equal(5000, order.DeliveryFee);
    }

    [Fact]
    public void PickupOnlyIsTheDefaultAndCollectionCompletesOnlySelectedGarments()
    {
        var order = new ShopOrder { Total = 6000, Quantity = 2 };
        var changes = new OrderChanges();
        Assert.True(changes.Fulfillment.Pickup);
        Assert.False(changes.Fulfillment.Delivery);
        changes.Fulfillment.Release(order, changes, new(Guid.NewGuid(), [1], DateTime.UtcNow, "Collected", 0, Collector: "Bisi"));
        Assert.Equal("Partially fulfilled", changes.Progress(order.Quantity));
        Assert.Equal("Bisi", Assert.Single(changes.Fulfillment.Attempts).Collector);
        Assert.False(changes.Blocked(0));
        Assert.True(changes.Fulfilled(1));
        Assert.Equal(6000, order.Total);
    }
}
