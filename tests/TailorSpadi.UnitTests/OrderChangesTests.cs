using TailorSpadi.Domain.Commerce;

namespace TailorSpadi.UnitTests;

public sealed class OrderChangesTests
{
    [Theory]
    [InlineData(1200, 100, 600.06, 50.01)]
    [InlineData(100000, 10000, 50000, 5000)]
    [InlineData(100000, 10000, 0, 0)]
    public void FixedDiscountUsesTheAgreedBasisAndRoundsOnce(decimal original, decimal discount, decimal retained, decimal expected)
    {
        var changes = new OrderChanges();
        changes.Events.Add(new(Guid.NewGuid(), Guid.NewGuid(), true, DateTime.UtcNow, "Discount", null, "",
            discount, DiscountBasis: original));
        Assert.Equal(expected, changes.DiscountFor(retained));
    }

    [Fact]
    public void ProposedChargesDoNotChangeTheGarmentDiscountOrTotalUntilApproved()
    {
        var changes = new OrderChanges();
        var offer = new OrderChange(Guid.NewGuid(), Guid.NewGuid(), true, DateTime.UtcNow, "Propose charge", null, "Buttons", 500);
        changes.Events.Add(offer);
        changes.Events.Add(new(Guid.NewGuid(), offer.Actor, true, DateTime.UtcNow, "Percentage discount", null, "", 10));
        Assert.Equal(0m, changes.Charges());
        Assert.Single(changes.PendingOffers());
        changes.Events.Add(new(Guid.NewGuid(), Guid.NewGuid(), false, DateTime.UtcNow, "Approve charge", null,
            offer.Reason, offer.Amount, Proposal: offer.RequestId));
        Assert.Empty(changes.PendingOffers());
        Assert.Equal(500m, changes.Charges());
        Assert.Equal(1000m, changes.DiscountFor(10000));
    }
}
