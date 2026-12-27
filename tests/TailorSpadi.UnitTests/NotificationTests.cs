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

    [Fact]
    public void RescheduleIncludesTheNewDateAndCustomerVisibleReason()
    {
        var changes = new OrderChanges();
        changes.Events.Add(Change("Reschedule", 1) with { Date = new(2027, 1, 4), Reason = "Fitting moved" });
        var order = new ShopOrder { UserId = Guid.NewGuid(), ChangesJson = JsonSerializer.Serialize(changes) };
        var alert = Assert.Single(OrderAlerts.ForOrder(order, false, false, "{}", false));
        Assert.False(alert.Management);
        Assert.Equal("Completion date changed to 04 Jan 2027 · Fitting moved · garment #02", alert.Message);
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

    [Theory]
    [InlineData("Fabric received")]
    [InlineData("Garment updated")]
    public void OnlyNewlyMissingMeasurementsNotifyTheCustomer(string action)
    {
        var line = new OrderLine(null, "Dress", 1, 5000, null, [], "", ["Waist"], [], "in");
        var order = new ShopOrder
        {
            UserId = Guid.NewGuid(),
            ItemsJson = JsonSerializer.Serialize(new[] { line }),
            Quantity = 1
        };
        var today = new DateOnly(2026, 4, 1);
        Assert.True(order.TryReview(Guid.NewGuid(), DateTime.UtcNow, today, [today], null));
        var changes = new OrderChanges();
        changes.Events.Add(Change(action, 0));
        order.ChangesJson = JsonSerializer.Serialize(changes);
        var preparation = new Preparation("Customer", ["waist"], [], "in", "customer", null, null, null, null);
        static string Snapshot(Preparation value) =>
            JsonSerializer.Serialize(new Dictionary<int, Preparation> { [0] = value });

        order.PreparationJson = Snapshot(preparation);
        Assert.Empty(OrderAlerts.ForOrder(order, false, false, "{}", false));

        var updated = preparation with { RequiredMeasurements = ["Waist", "Length"] };
        order.PreparationJson = Snapshot(updated);
        var alert = Assert.Single(OrderAlerts.ForOrder(order, false, false, "{}", false, Snapshot(preparation)));
        Assert.Equal("Measurements needed for garment #01", alert.Message);
        Assert.False(alert.Management);

        order.PreparationJson = Snapshot(updated with { Wearer = "New wearer" });
        Assert.Empty(OrderAlerts.ForOrder(order, false, false, "{}", false, Snapshot(updated)));
        order.PreparationJson = Snapshot(updated with { Measurements = new() { ["length"] = 42 } });
        Assert.Empty(OrderAlerts.ForOrder(order, false, false, "{}", false, Snapshot(updated)));
    }

    [Theory]
    [InlineData("Awaiting approval", "Alteration awaiting your approval")]
    [InlineData("In progress", "Alteration accepted")]
    public void AlterationNoticeDescribesTheNextAction(string status, string message)
    {
        var changes = new OrderChanges();
        var id = Guid.NewGuid();
        changes.Events.Add(Change("Accept alteration", 0) with { AlterationId = id });
        changes.Alterations.Add(new(id, 0, "Private work details", [], status));
        var order = new ShopOrder { UserId = Guid.NewGuid(), ChangesJson = JsonSerializer.Serialize(changes) };
        var alert = Assert.Single(OrderAlerts.ForOrder(order, false, false, "{}", false));
        Assert.False(alert.Management);
        Assert.Equal(message + " · garment #01", alert.Message);
    }

    private static OrderChange Change(string action, int garment) =>
        new(Guid.NewGuid(), Guid.NewGuid(), true, DateTime.UtcNow, action, garment, "private", ReleasedWithBalance: 380);
}
