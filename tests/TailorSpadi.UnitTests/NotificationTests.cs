using System.Text.Json;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.Domain.Commerce;

namespace TailorSpadi.UnitTests;

public sealed class NotificationTests
{
    [Fact]
    public void ReadyBatchContainsOnlyNewGarmentsAndNoPrivateData()
    {
        var changes = new OrderChanges();
        changes.Events.Add(Change("Sewing → Ready for collection", 0));
        string before = JsonSerializer.Serialize(changes);
        changes.Events.Add(Change("Sewing → Ready for collection", 1));
        changes.Events.Add(Change("Cutting → Ready for collection", 2));
        var order = new ShopOrder { UserId = Guid.NewGuid(), ChangesJson = JsonSerializer.Serialize(changes) };

        var alert = Assert.Single(OrderAlerts.ForOrder(order, false, false, before, false));
        Assert.False(alert.Management);
        Assert.Equal("Ready for pickup or delivery · garments #02, #03", alert.Message);
        Assert.Empty(OrderAlerts.ForOrder(order, false, false, order.ChangesJson, false));
    }

    [Theory]
    [InlineData("Payment recorded")]
    [InlineData("Payment corrected")]
    [InlineData("Cutting → Sewing")]
    [InlineData("Mark urgent")]
    [InlineData("Measurements corrected")]
    public void RoutineUpdatesAndPaymentsAreSilent(string action)
    {
        var changes = new OrderChanges();
        changes.Events.Add(Change(action, 0));
        var order = new ShopOrder { UserId = Guid.NewGuid(), ChangesJson = JsonSerializer.Serialize(changes) };
        Assert.Empty(OrderAlerts.ForOrder(order, false, false, "{}", false));
    }

    [Fact]
    public void CancellationRequestGoesToManagementAndWalkInsStayOffline()
    {
        var changes = new OrderChanges();
        changes.Events.Add(Change("Request cancellation", 0) with { Management = false });
        var order = new ShopOrder { UserId = Guid.NewGuid(), ChangesJson = JsonSerializer.Serialize(changes) };
        var alert = Assert.Single(OrderAlerts.ForOrder(order, false, false, "{}", false));
        Assert.True(alert.Management);
        Assert.DoesNotContain("private", alert.Message);
        Assert.Empty(OrderAlerts.ForOrder(new ShopOrder { WalkInId = Guid.NewGuid() }, true, false, "{}", false));
    }

    [Fact]
    public void QuotationsAndRepliesGoToOppositeParties()
    {
        var design = new DesignRequest();
        Assert.True(OrderAlerts.Design(design, true).Management);
        design.Revision++;
        var quote = OrderAlerts.Design(design, false);
        Assert.False(quote.Management);
        design.Revision++;
        design.RespondedAtUtc = DateTime.UtcNow;
        var reply = OrderAlerts.Design(design, false);
        Assert.True(reply.Management);
        Assert.NotEqual(quote.Key, reply.Key);
    }

    private static OrderChange Change(string action, int garment) =>
        new(Guid.NewGuid(), Guid.NewGuid(), true, DateTime.UtcNow, action, garment, "private", ReleasedWithBalance: 380);
}
