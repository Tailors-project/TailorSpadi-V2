using System.Net;
using System.Text.Json;
using TailorSpadi.Application.Features.Catalog;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.IntegrationTests.Support;

namespace TailorSpadi.IntegrationTests;

public sealed class CartJourneyTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    private const string Manage = "/api/backoffice/catalog/styles";
    private const string Cart = "/api/cart";
    private const string Items = Cart + "/items";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task ReturningGuestCanMergeOnceAndEditMeasuredGarmentsAcrossSessions()
    {
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        var shirt = await PublishAsync(host, owner, StyleDetails.Empty with
        {
            Name = "Linen Senator",
            Price = 18000,
            RequiredMeasurements = ["Chest"]
        });
        var add = new { styleId = shirt.Id, quantity = 1 };
        var first = await App.PostAsync(host, Items, add, cookieGuard: true);
        string name = first.SetCookie("__Host-ts_guest_cart") is null ? "ts_guest_cart" : "__Host-ts_guest_cart";
        string cookie = name + "=" + first.SetCookie(name);
        Assert.Contains(first.Response.Headers.GetValues("Set-Cookie"), header =>
            header.StartsWith(name + "=", StringComparison.Ordinal) && header.Contains("max-age=7776000", StringComparison.OrdinalIgnoreCase));
        await App.PostAsync(host, Items, add, cookie: cookie, cookieGuard: true);
        var restored = Read<CartView>(await App.SendAsync(HttpMethod.Get, host, Cart, cookie: cookie));
        Assert.Equal(2, restored.Quantity);
        Assert.Equal(36000m, restored.Total);
        var other = await App.OnboardTenantAsync("Second Studio");
        Assert.Empty(Read<CartView>(await App.SendAsync(HttpMethod.Get, other.Subdomain + ".localhost", Cart, cookie: cookie)).Items);

        Account customer = await App.RegisterCustomerAsync(host);
        string phone = (await App.LoginAsync(host, customer)).AccessToken;
        var merged = Read<CartView>(await App.PostAsync(host, Cart + "/merge", bearer: phone, cookie: cookie, cookieGuard: true));
        var line = Assert.Single(merged.Items);
        Assert.Equal(2, line.Quantity);
        var split = Read<CartView>(await App.PostAsync(host, $"{Items}/{line.Id}/split", bearer: phone, cookieGuard: true));
        Assert.Equal(36000m, split.Total);
        var profile = await App.PostAsync(host, "/api/customer/measurements",
            new { name = "My size", unit = "cm", values = new { Chest = 81.28m, Waist = 70 } }, phone);
        Guid profileId = profile.Json.GetProperty("id").GetGuid();
        foreach (var garment in split.Items)
        {
            var edit = new { quantity = 1, profileId, instructions = garment.Id == line.Id ? "Add a chest pocket" : "" };
            Assert.Equal(HttpStatusCode.OK, (await App.SendAsync(HttpMethod.Put, host, $"{Items}/{garment.Id}", edit, phone, cookieGuard: true)).Status);
        }
        await App.PostAsync(host, "/api/customer/addresses",
            new { label = "Home", line1 = "1 Green Road", city = "Ikeja", state = "Lagos", country = "Nigeria" }, phone);

        string laptop = (await App.LoginAsync(host, customer)).AccessToken;
        var review = Read<CartView>(await App.GetAsync(host, Cart, laptop));
        Assert.Equal(2, review.Items.Count);
        Assert.Equal(36000m, review.Total);
        Assert.All(review.Items, item =>
        {
            Assert.Equal(profileId, item.ProfileId);
            Assert.Equal("cm", item.Unit);
            Assert.Equal(81.28m, item.Measurements["Chest"]);
            Assert.Single(item.Measurements);
            Assert.Empty(item.MissingMeasurements);
            Assert.Equal(item.Id == line.Id ? "Add a chest pocket" : "", item.Instructions);
        });
        Assert.Equal("1 Green Road", Assert.Single(Read<AddressView[]>(await App.GetAsync(host, "/api/customer/addresses", laptop))).Line1);
        var change = new { quantity = 2, profileId, instructions = "Add a chest pocket", expectedRevision = review.Revision };
        await App.SendAsync(HttpMethod.Put, host, $"{Items}/{line.Id}", change, laptop, cookieGuard: true);
        var reopened = Read<CartView>(await App.GetAsync(host, Cart, phone));
        Assert.Equal(3, reopened.Quantity);
        Assert.Equal(54000m, reopened.Total);
    }

    [Fact]
    public async Task ReturningGuestMustConfirmEachPriceAndOnlyAvailableStylesCountTowardsTotal()
    {
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        var shirt = await PublishAsync(host, owner, StyleDetails.Empty with { Name = "Linen Senator", Price = 18000 });
        var add = new { styleId = shirt.Id, quantity = 1 };
        var first = await App.PostAsync(host, Items, add, cookieGuard: true);
        string name = first.SetCookie("__Host-ts_guest_cart") is null ? "ts_guest_cart" : "__Host-ts_guest_cart";
        string cookie = name + "=" + first.SetCookie(name);
        await App.PostAsync(host, Items, add, cookie: cookie, cookieGuard: true);
        async Task<CartView> ReopenAsync() => Read<CartView>(await App.SendAsync(HttpMethod.Get, host, Cart, cookie: cookie));

        shirt = await PublishAsync(host, owner, shirt.Draft with { Price = 20000 }, shirt);
        var changed = await ReopenAsync();
        Assert.Equal(2, changed.Items.Count);
        Assert.Equal(0m, changed.Total);
        Assert.All(changed.Items, item =>
        {
            Assert.True(item.PriceChanged);
            Assert.Equal(18000m, item.AcceptedPrice);
            Assert.Equal(20000m, item.CurrentPrice);
        });
        var stale = await App.SendAsync(HttpMethod.Put, host, $"{Items}/{changed.Items[0].Id}",
            new { quantity = 1, acceptPrice = 19000 }, cookie: cookie, cookieGuard: true);
        Assert.Equal("price_changed", stale.Code);
        for (int i = 0; i < changed.Items.Count; i++)
        {
            var accepted = Read<CartView>(await App.SendAsync(HttpMethod.Put, host, $"{Items}/{changed.Items[i].Id}",
                new { quantity = 1, acceptPrice = 20000 }, cookie: cookie, cookieGuard: true));
            Assert.Equal(20000m * (i + 1), accepted.Total);
        }

        shirt = await PublishAsync(host, owner, shirt.Draft with { Available = false }, shirt);
        Assert.False(Read<PublicStyle>(await App.GetAsync(host, "/api/catalog/styles/" + shirt.Slug)).Orderable);
        Assert.Equal("garment_unavailable", (await App.PostAsync(host, Items, add, cookie: cookie, cookieGuard: true)).Code);
        var unavailable = await ReopenAsync();
        Assert.Equal(0m, unavailable.Total);
        Assert.All(unavailable.Items, item => Assert.False(item.IsAvailable));
        var tunic = await PublishAsync(host, owner, StyleDetails.Empty with { Name = "Linen Tunic", Price = 12000 });
        await App.PostAsync(host, Items, new { styleId = tunic.Id, quantity = 1 }, cookie: cookie, cookieGuard: true);
        await App.PostAsync(host, $"{Manage}/{shirt.Id}/unpublish", new { shirt.Version }, owner);
        Assert.Equal(HttpStatusCode.NotFound, (await App.GetAsync(host, "/api/catalog/styles/" + shirt.Slug)).Status);
        var mixed = await ReopenAsync();
        Assert.Equal(3, mixed.Items.Count);
        Assert.Equal(tunic.Id, Assert.Single(mixed.Items, item => item.IsAvailable).StyleId);
        Assert.Equal(12000m, mixed.Total);
        await App.PostAsync(host, $"{Manage}/{tunic.Id}/unpublish", new { tunic.Version }, owner);
        var hidden = await ReopenAsync();
        Assert.Equal(3, hidden.Items.Count);
        Assert.All(hidden.Items, item => Assert.False(item.IsAvailable));
        Assert.Equal(0m, hidden.Total);
    }

    private async Task<ManagedStyle> PublishAsync(string host, string owner, StyleDetails details, ManagedStyle? style = null)
    {
        style ??= Read<ManagedStyle>(await App.PostAsync(host, Manage, bearer: owner));
        string path = $"{Manage}/{style.Id}";
        var saved = Read<ManagedStyle>(await App.PutAsync(host, path, new { style.Version, details }, owner));
        return Read<ManagedStyle>(await App.PostAsync(host, path + "/publish", new { saved.Version }, owner));
    }

    private static T Read<T>(ApiResult result)
    {
        Assert.Equal(HttpStatusCode.OK, result.Status);
        return JsonSerializer.Deserialize<T>(result.Body, Json)!;
    }
}
