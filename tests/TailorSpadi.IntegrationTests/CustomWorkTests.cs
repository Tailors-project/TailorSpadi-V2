using System.Net;
using System.Text.Json;
using TailorSpadi.Application.Features.Catalog;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.IntegrationTests.Support;

namespace TailorSpadi.IntegrationTests;

public sealed class CustomWorkTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    private const string Customer = "/api/customer/orders";
    private const string Business = "/api/backoffice/orders";
    private static readonly DateOnly Due = new(2099, 6, 1);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly MutableTimeProvider _clock = new();
    protected override TimeProvider Clock => _clock;

    [Fact]
    public async Task PrivateDesignRequiresLatestUnexpiredQuoteAndCreatesOneOrder()
    {
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        var identity = await App.RegisterCustomerAsync(host);
        string buyer = (await App.LoginAsync(host, identity)).AccessToken;
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        var input = new DesignInput(Guid.NewGuid(), "Gown", "Lace sleeves", 2, Due, "Ada Obi", "in", new() { ["Bust"] = 36 }, []);
        var design = Read<DesignView>(await App.PostAsync(host, Customer + "/designs", input, buyer));
        Guid id = design.Request.Id;
        Assert.Equal(id, Read<DesignView>(await App.PostAsync(host, Customer + "/designs", input, buyer)).Request.Id);
        string path = $"{Business}/designs/{id}/quotes";
        string answer = $"{Customer}/designs/{id}/answer";
        Assert.Equal(HttpStatusCode.NotFound, (await App.GetAsync(host, $"{Customer}/designs/{id}", owner)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync(host, $"{Business}/designs/{id}", buyer)).Status);
        var terms = new QuoteInput(1, 50000, Due, "customer", RequiredMeasurements: ["Bust"]);
        // Age the quote without issuing authentication tokens dated in the future.
        _clock.Advance(TimeSpan.FromDays(-8));
        var sent = Read<DesignView>(await App.PostAsync(host, path, terms, owner));
        var quote = Assert.Single(sent.Quotes);
        Assert.Equal(TimeSpan.FromDays(7), quote.ExpiresAtUtc - quote.SentAtUtc);
        _clock.Reset();
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync(host, answer, new QuoteDecision(2, true), buyer)).Status);
        var revised = Read<DesignView>(await App.PostAsync(host, path, terms with { Revision = 2 }, owner));
        Assert.Equal(2, revised.Quotes.Length);
        Read<DesignView>(await App.PostAsync(host, path, terms with { Revision = 3 }, owner));
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync(host, answer, new QuoteDecision(3, true), buyer)).Status);
        var declined = Read<DesignView>(await App.PostAsync(host, answer, new QuoteDecision(4, false), buyer));
        Assert.Equal("Declined", declined.Request.Status);
        Read<DesignView>(await App.PostAsync(host, path, terms with { Revision = 5 }, owner));
        var results = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ =>
            App.PostAsync(host, answer, new QuoteDecision(6, true), buyer)));
        var accepted = results.Select(Read<DesignView>).ToArray();
        Assert.Equal(accepted[0].Request.OrderId, accepted[1].Request.OrderId);
        var order = Assert.Single(Read<OrderSummary[]>(await App.GetAsync(host, Customer, buyer)));
        Assert.Equal("Accepted", order.Status);
        Assert.Equal(100000m, order.Total);
        Assert.Equal(order.Id, accepted[0].Request.OrderId);
        var view = Read<OrderView>(await App.GetAsync(host, $"{Customer}/{order.Id}", buyer));
        var preparation = new PreparationInput(view.Revision, "Ada Obi", ["Bust"], new() { ["Bust"] = 36 },
            "in", "tailor", false, null, null);
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PutAsync(host, $"{Business}/{order.Id}/garments/0", preparation, owner)).Status);
        Assert.Equal("Ada Obi", view.Items[0].Wearer);
        Assert.Equal(36, view.Items[0].Measurements["Bust"]);
        Assert.All(view.Garments, row => Assert.Equal(Due, row.CompletionDate));

        async Task<OrderView> ChangeAsync(bool manager, string action, int? index = null, decimal amount = 0, Guid? proposal = null)
        {
            var body = new ChangeInput(Guid.NewGuid(), view.Revision, action, index, "Agreed details", amount,
                action == "Reschedule" ? Due.AddDays(1) : null, proposal, true);
            return Read<OrderView>(await App.PostAsync(host, $"{(manager ? Business : Customer)}/{order.Id}/changes", body, manager ? owner : buyer));
        }

        view = await ChangeAsync(true, "Discount", amount: 10000);
        Assert.Equal(90000m, view.Order.Total);
        view = await ChangeAsync(false, "Request cancellation", 0);
        Assert.True(view.Garments[0].OnHold);
        Assert.False(view.Garments[1].OnHold);
        view = await ChangeAsync(true, "Reschedule", 1);
        Assert.Equal(Due, view.History.Last().PreviousDate);
        view = await ChangeAsync(false, "Withdraw", 0);
        Assert.False(view.Garments[0].OnHold);
        view = await ChangeAsync(false, "Request cancellation", 0);
        view = await ChangeAsync(true, "Approve cancellation", 0);
        Assert.True(view.Garments[0].Cancelled);
        Assert.Equal(45000m, view.Order.Total);
        Assert.Equal(5000m, view.Discount);
        view = await ChangeAsync(true, "Propose charge", amount: 1000);
        Assert.Equal(45000m, view.Order.Total);
        view = await ChangeAsync(false, "Approve", proposal: view.History.Last().OfferId);
        Assert.Equal(46000m, view.Order.Total);
        view = await ChangeAsync(true, "Propose instructions", 1);
        view = await ChangeAsync(false, "Approve", proposal: view.History.Last().OfferId);
        Assert.Equal("Agreed details", view.Garments[1].Instructions);
        var copies = Read<OrderLine[]>(await App.PostAsync(host, $"{Business}/{order.Id}/repeat", bearer: owner));
        Assert.Equal(2, copies.Length);
        Assert.Equal("Agreed details", copies[1].Instructions);
        Assert.All(copies, row => Assert.Equal(0, row.Price));
        view = await ChangeAsync(true, "Cancel");
        Assert.Equal("Cancelled", view.Order.Status);
        Assert.Equal(0m, view.Order.Total);
    }

    [Fact]
    public async Task PendingCancellationRacesAcceptanceAndRepeatUsesCurrentCatalog()
    {
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        string buyer = (await App.LoginAsync(host, await App.RegisterCustomerAsync(host))).AccessToken;
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        const string catalog = "/api/backoffice/catalog/styles";
        var style = Read<ManagedStyle>(await App.PostAsync(host, catalog, bearer: owner));
        string path = $"{catalog}/{style.Id}";
        async Task<ManagedStyle> PublishAsync(decimal price)
        {
            var details = StyleDetails.Empty with { Name = "Linen shirt", Price = price };
            var saved = Read<ManagedStyle>(await App.PutAsync(host, path, new { style.Version, details }, owner));
            return Read<ManagedStyle>(await App.PostAsync(host, path + "/publish", new { saved.Version }, owner));
        }

        style = await PublishAsync(3000);
        var cart = Read<CartView>(await App.PostAsync(host, "/api/cart/items", new { styleId = style.Id, quantity = 1 }, buyer, cookieGuard: true));
        var order = Read<OrderSummary>(await App.PostAsync(host, Customer,
            new CheckoutInput(Guid.NewGuid(), cart.Revision, cart.ReviewToken, null), buyer));
        var responses = await Task.WhenAll(
            App.PostAsync(host, $"{Customer}/{order.Id}/changes", new ChangeInput(Guid.NewGuid(), 1, "Cancel", Confirmed: true), buyer),
            App.PostAsync(host, $"{Business}/{order.Id}/accept", new AcceptOrderInput([Due], 1), owner));
        Assert.Single(responses, row => row.Status == HttpStatusCode.OK);
        Assert.Single(responses, row => row.Status == HttpStatusCode.Conflict);
        style = await PublishAsync(4500);
        cart = Read<CartView>(await App.GetAsync(host, "/api/cart", buyer));
        string repeat = $"{Customer}/{order.Id}/repeat?cartRevision={cart.Revision}";
        var draft = Assert.Single(Read<OrderLine[]>(await App.PostAsync(host, repeat, bearer: buyer)));
        Assert.Equal(4500, draft.Price);
        Assert.Empty(draft.Measurements);
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync(host, repeat, bearer: buyer)).Status);
        await App.PostAsync(host, path + "/unpublish", new { style.Version }, owner);
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync(host, repeat, bearer: buyer)).Status);
    }

    private static T Read<T>(ApiResult result)
    {
        Assert.Equal(HttpStatusCode.OK, result.Status);
        return JsonSerializer.Deserialize<T>(result.Body, Json)!;
    }
}
