using System.Net;
using System.Text.Json;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.Domain.Commerce;
using TailorSpadi.IntegrationTests.Support;

namespace TailorSpadi.IntegrationTests;

public sealed class FulfillmentTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    private const string Business = "/api/backoffice/orders";
    private const string Customer = "/api/customer/orders";
    private const string Endpoint = "/fulfillment";

    [Fact]
    public async Task SplitDeliveryRequiresApprovalAndReturnBeforeCancellation()
    {
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        string buyer = (await App.LoginAsync(host, await App.RegisterCustomerAsync(host))).AccessToken;
        var settings = Read<FulfillmentSettings>(await App.GetAsync(host, Business + Endpoint, owner));
        Assert.True(settings.Pickup);
        Assert.False(settings.Delivery);
        Read<FulfillmentSettings>(await App.PutAsync(host, Business + Endpoint, new FulfillmentSettings(false, true, settings.Version), owner));
        var due = new DateOnly(2099, 6, 1);
        var design = Read<DesignView>(await App.PostAsync(host, Customer + "/designs",
            new DesignInput(Guid.NewGuid(), "Gown", "Lace sleeves", 3, due, "Ada Obi", null, null, []), buyer));
        string path = $"/designs/{design.Request.Id}";
        Read<DesignView>(await App.PostAsync(host, Business + path + "/quotes", new QuoteInput(1, 50000, due, "tailor"), owner));
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PostAsync(host, Customer + path + "/answer", new QuoteDecision(2, true), buyer)).Status);
        var accepted = Read<DesignView>(await App.PostAsync(host, Customer + path + "/answer",
            new QuoteDecision(2, true, "Delivery", "1 Park Road"), buyer));
        string order = Business + "/" + accepted.Request.OrderId;
        string mine = Customer + "/" + accepted.Request.OrderId;
        var view = Read<OrderView>(await App.GetAsync(host, order, owner));

        async Task ActAsync(FulfillmentInput input, bool manager = true)
        {
            view = Read<OrderView>(await App.PostAsync(host, (manager ? order : mine) + Endpoint, input, manager ? owner : buyer));
        }

        await ActAsync(new(Guid.NewGuid(), view.Revision, "Quote", Fee: 5000));
        var stage = new StageInput(view.Revision, [new(0), new(1)], OrderChanges.Ready);
        Assert.All(Read<StageResult[]>(await App.PostAsync(host, order + "/stages", stage, owner)), result => Assert.True(result.Updated));
        view = Read<OrderView>(await App.GetAsync(host, order, owner));
        Assert.Equal(150000, view.Order.Total);
        var blocked = new FulfillmentInput(Guid.NewGuid(), view.Revision, "Dispatch", [0], Confirmed: true, AcknowledgedBalance: 150000);
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PostAsync(host, order + Endpoint, blocked, owner)).Status);
        var shortcut = new StageInput(view.Revision, [new(0)], OrderChanges.Delivered, Confirmed: true, AcknowledgedBalance: 150000);
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync(host, order + "/stages", shortcut, owner)).Status);
        await ActAsync(new(Guid.NewGuid(), view.Revision, "Decline"), false);
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PostAsync(host, mine + Endpoint,
            new FulfillmentInput(Guid.NewGuid(), view.Revision, "Pickup"), buyer)).Status);
        await ActAsync(new(Guid.NewGuid(), view.Revision, "Quote", Fee: 3000));
        await ActAsync(new(Guid.NewGuid(), view.Revision, "Approve"), false);
        Assert.Equal(153000, view.Order.Total);
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync(host, order + Endpoint, blocked with { Revision = view.Revision }, owner)).Status);
        var dispatch = blocked with { Revision = view.Revision, AcknowledgedBalance = 153000 };
        await ActAsync(dispatch);
        await ActAsync(dispatch);
        var first = Assert.Single(view.Fulfillment.Attempts);
        await ActAsync(new(Guid.NewGuid(), view.Revision, "Fail", AttemptId: first.Id, Reason: "No answer", Confirmed: true));
        view = Read<OrderView>(await App.PostAsync(host, mine + "/changes",
            new ChangeInput(Guid.NewGuid(), view.Revision, "Request cancellation", 0, "Changed plans"), buyer));
        var cancel = new ChangeInput(Guid.NewGuid(), view.Revision, "Approve cancellation", 0, Confirmed: true);
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync(host, order + "/changes", cancel, owner)).Status);
        await ActAsync(new(Guid.NewGuid(), view.Revision, "Return", AttemptId: first.Id, Confirmed: true));
        view = Read<OrderView>(await App.PostAsync(host, mine + "/changes", new ChangeInput(Guid.NewGuid(), view.Revision, "Withdraw", 0), buyer));
        await ActAsync(new(Guid.NewGuid(), view.Revision, "Address", Address: "2 Park Road"), false);
        Assert.Equal("1 Park Road", view.Fulfillment.Attempts[0].Address);
        Assert.Equal("No answer", view.Fulfillment.Attempts[0].Failure);
        var extra = new FulfillmentInput(Guid.NewGuid(), view.Revision, "Quote", Fee: 1000);
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PostAsync(host, order + Endpoint, extra, owner)).Status);
        await ActAsync(extra with { Reviewed = true });
        await ActAsync(new(Guid.NewGuid(), view.Revision, "Approve"), false);
        await ActAsync(new(Guid.NewGuid(), view.Revision, "Dispatch", [0], Confirmed: true, AcknowledgedBalance: 154000));
        var confirm = new FulfillmentInput(Guid.NewGuid(), view.Revision, "Deliver", AttemptId: view.Fulfillment.Attempts[^1].Id, Confirmed: true);
        await ActAsync(confirm, false);
        Assert.Equal("Partially fulfilled", view.Progress);
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PostAsync(host, order + Endpoint,
            confirm with { RequestId = Guid.NewGuid(), Revision = view.Revision }, owner)).Status);
        await ActAsync(new(Guid.NewGuid(), view.Revision, "Quote", Fee: 0));
        await ActAsync(new(Guid.NewGuid(), view.Revision, "Dispatch", [1], Confirmed: true, AcknowledgedBalance: 154000));
        // The last garment at the shop has a separate fee. Keep it on hold, then
        // remove it on cancellation even while another dispatch is outstanding.
        await ActAsync(new(Guid.NewGuid(), view.Revision, "Quote", Fee: 2000, Reviewed: true));
        await ActAsync(new(Guid.NewGuid(), view.Revision, "Approve"), false);
        view = Read<OrderView>(await App.PostAsync(host, mine + "/changes",
            new ChangeInput(Guid.NewGuid(), view.Revision, "Request cancellation", 2, "No longer needed"), buyer));
        Assert.Equal(6000, view.Order.DeliveryFee);
        view = Read<OrderView>(await App.PostAsync(host, order + "/changes",
            new ChangeInput(Guid.NewGuid(), view.Revision, "Approve cancellation", 2, Confirmed: true), owner));
        Assert.Null(view.Fulfillment.Fee);
        Assert.Equal(4000, view.Order.DeliveryFee);
        Assert.Equal(104000, view.Order.Total);
        await ActAsync(new(Guid.NewGuid(), view.Revision, "Deliver", AttemptId: view.Fulfillment.Attempts[^1].Id, Confirmed: true));
        Assert.Equal("Fulfilled", view.Progress);
        Assert.Equal(4000, view.Order.DeliveryFee);
        Assert.Equal(104000, Read<OrderView>(await App.GetAsync(host, order, owner)).Payments!.Order.Balance.Outstanding);
    }

    private static T Read<T>(ApiResult result)
    {
        Assert.Equal(HttpStatusCode.OK, result.Status);
        return JsonSerializer.Deserialize<T>(result.Body, JsonSerializerOptions.Web)!;
    }
}
