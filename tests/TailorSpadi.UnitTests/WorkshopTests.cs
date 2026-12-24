using TailorSpadi.Domain.Commerce;

namespace TailorSpadi.UnitTests;

public sealed class WorkshopTests
{
    [Fact]
    public void ProgressIgnoresCancelledGarmentsAndKeepsTheStageOnHold()
    {
        var changes = new OrderChanges();
        Assert.Equal("Awaiting production", changes.Progress(3));
        changes.Production[0] = "Sewing";
        changes.OnHold.Add(0);
        Assert.True(changes.Blocked(0));
        Assert.False(changes.Blocked(1));
        Assert.Equal("In production", changes.Progress(3));
        changes.OnHold.Clear();
        Assert.Equal("Sewing", changes.Stage(0));
        changes.Production[1] = OrderChanges.Delivered;
        Assert.True(changes.Blocked(1));
        Assert.Equal("Partially fulfilled", changes.Progress(3));
        changes.Cancelled.UnionWith([0, 2]);
        Assert.Equal("Fulfilled", changes.Progress(3));
    }
}
