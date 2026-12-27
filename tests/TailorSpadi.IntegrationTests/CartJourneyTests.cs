using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using TailorSpadi.Application.Features.Catalog;
using TailorSpadi.Application.Features.Commerce;
using TailorSpadi.Infrastructure.Persistence;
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

    [Fact]
    public async Task CheckoutIsAtomicIsolatedAndRetainsUnpurchasedGarments()
    {
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        string buyer = (await App.LoginAsync(host, await App.RegisterCustomerAsync(host))).AccessToken;
        var shirt = await PublishAsync(host, owner, StyleDetails.Empty with
        {
            Name = "Linen shirt",
            Price = 9000,
            ProductionDays = 3,
            RequiredMeasurements = ["Chest", "Shoulder"]
        });
        var second = await PublishAsync(host, owner, StyleDetails.Empty with { Name = "Jacket", Price = 15000 });
        const string orders = "/api/customer/orders";
        const string business = "/api/backoffice/orders";
        const string profiles = "/api/customer/measurements";
        var profile = Read<MeasurementView>(await App.PostAsync(host, profiles,
            new { name = "Work", unit = "in", values = new { Chest = 40, Waist = 30 } }, buyer));
        var cart = Read<CartView>(await App.PostAsync(host, Items,
            new { styleId = shirt.Id, quantity = 2, instructions = "Cuffs", profileId = profile.Id }, buyer, cookieGuard: true));
        Assert.Single(cart.Items);
        var stale = new CheckoutInput(Guid.NewGuid(), cart.Revision, cart.ReviewToken, null);
        cart = Read<CartView>(await App.PostAsync(host, Items, new { styleId = second.Id, quantity = 1 }, buyer, cookieGuard: true));
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync(host, orders, stale, buyer)).Status);
        var input = stale with { Revision = cart.Revision };
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync(host, orders, input, buyer)).Status);
        await App.PostAsync(host, $"{Manage}/{second.Id}/unpublish", new { second.Version }, owner);
        shirt = await PublishAsync(host, owner, shirt.Draft with { Price = 9500 }, shirt);
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync(host, orders, input, buyer)).Status);
        shirt = await PublishAsync(host, owner, shirt.Draft with { Price = 9000, RequiredMeasurements = ["Chest", "Waist"] }, shirt);
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync(host, orders, input, buyer)).Status);
        await PublishAsync(host, owner, shirt.Draft with { RequiredMeasurements = ["Chest", "Shoulder"] }, shirt);
        var changed = await App.PutAsync(host, $"{profiles}/{profile.Id}",
            new { name = "Work", unit = "in", values = new { Chest = 42, Waist = 30 } }, buyer);
        Assert.Equal(HttpStatusCode.OK, changed.Status);
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync(host, orders, input, buyer)).Status);
        var refreshed = Read<CartView>(await App.GetAsync(host, Cart, buyer));
        input = input with { ReviewToken = refreshed.ReviewToken };
        var attempts = await Task.WhenAll(App.PostAsync(host, orders, input, buyer), App.PostAsync(host, orders, input, buyer));
        var order = Read<OrderSummary>(attempts[0]);
        Assert.Equal(order.Id, Read<OrderSummary>(attempts[1]).Id);
        Assert.Equal("Pending", order.Status);
        Assert.Equal(18000m, order.Total);
        Assert.Equal(2, order.Quantity);
        var pending = Read<OrderView>(await App.GetAsync(host, $"{orders}/{order.Id}", buyer));
        Assert.Equal(1, pending.Revision);
        Assert.Equal(second.Id, Assert.Single(Read<CartView>(await App.GetAsync(host, Cart, buyer)).Items).StyleId);
        Assert.Equal(order.Id, Assert.Single(Read<List<OrderSummary>>(await App.GetAsync(host, business, owner))).Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync(host, business, buyer)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await App.GetAsync(host, $"{orders}/{order.Id}", owner)).Status);
        var other = await App.OnboardTenantAsync("Second Studio");
        string otherHost = other.Subdomain + ".localhost";
        string otherOwner = (await App.LoginAsync(otherHost, other.Owner)).AccessToken;
        Assert.Equal(HttpStatusCode.NotFound, (await App.GetAsync(otherHost, $"{business}/{order.Id}", otherOwner)).Status);
        await App.PutAsync(host, $"{profiles}/{profile.Id}", new { name = "Work", unit = "in", values = new { Chest = 43 } }, buyer);
        string path = $"{business}/{order.Id}";
        var due = new DateOnly(2099, 2, 10);
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PostAsync(host, path + "/accept", new AcceptOrderInput([due], 1), owner)).Status);
        var accepted = Read<OrderView>(await App.PostAsync(host, path + "/accept", new AcceptOrderInput([due, due.AddDays(1)], 1), owner));
        Assert.Equal("Accepted", accepted.Order.Status);
        Assert.Equal(HttpStatusCode.Conflict, (await App.PostAsync(host, path + "/decline", new { reason = "Late", revision = 1 }, owner)).Status);
        var details = Read<OrderView>(await App.GetAsync(host, $"{orders}/{order.Id}", buyer));
        Assert.Equal(2, details.Revision);
        Assert.Equal(2, details.Garments.Select(row => row.Number).Distinct().Count());
        Assert.Equal(due.AddDays(1), details.Garments[1].CompletionDate);
        Assert.Equal(accepted.Garments, details.Garments);
        Assert.Equal(pending.Garments.Select(row => row.Number), details.Garments.Select(row => row.Number));
        var item = Assert.Single(details.Items);
        Assert.Equal(42m, Assert.Single(item.Measurements).Value);
        Assert.Equal("Cuffs", item.Instructions);
        Assert.Equal(3, item.ProductionDays);
    }

    [Fact]
    public async Task WalkInOrdersAreAcceptedAndOnlineDeclinesRemainVisible()
    {
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        const string business = "/api/backoffice/orders";
        var person = Read<CustomerEntry>(await App.PostAsync(host, "/api/backoffice/customers",
            new { name = "Ada", unit = "cm", measurements = new { Chest = 90 } }, owner));
        var due = new DateOnly(2099, 3, 10);
        var input = new WalkInOrderInput(Guid.NewGuid(), person.Id, [new("Gown", 6000, due, "Silk"), new("Skirt", 4500, due, null)]);
        var walkIn = Read<OrderSummary>(await App.PostAsync(host, business, input, owner));
        Assert.Equal("Accepted", walkIn.Status);
        Assert.Equal(10500m, walkIn.Total);
        Assert.Equal(walkIn.Id, Read<OrderSummary>(await App.PostAsync(host, business, input, owner)).Id);
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PostAsync(host, business,
            input with { RequestId = Guid.NewGuid(), Garments = [new("Bad", -5, due, null)] }, owner)).Status);
        string buyer = (await App.LoginAsync(host, await App.RegisterCustomerAsync(host))).AccessToken;
        const string orders = "/api/customer/orders";
        Assert.Empty(Read<List<OrderSummary>>(await App.GetAsync(host, orders, buyer)));
        var shirt = await PublishAsync(host, owner, StyleDetails.Empty with { Name = "Shirt", Price = 9000 });
        var cart = Read<CartView>(await App.PostAsync(host, Items, new { styleId = shirt.Id, quantity = 1 }, buyer, cookieGuard: true));
        var order = Read<OrderSummary>(await App.PostAsync(host, orders,
            new CheckoutInput(Guid.NewGuid(), cart.Revision, cart.ReviewToken, null), buyer));
        var declined = await App.PostAsync(host, $"{business}/{order.Id}/decline", new { reason = "Fully booked", revision = 1 }, owner);
        Assert.Equal("Declined", Read<OrderView>(declined).Order.Status);
        Assert.Equal("Fully booked", Read<OrderView>(await App.GetAsync(host, $"{orders}/{order.Id}", buyer)).DeclineReason);
    }

    [Fact]
    public async Task WearersSettingsAndFabricRemainPrivateAndPreservePreviousValues()
    {
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        string buyer = (await App.LoginAsync(host, await App.RegisterCustomerAsync(host))).AccessToken;
        const string settings = "/api/backoffice/measurement-settings";
        const string customers = "/api/backoffice/customers";
        const string orders = "/api/backoffice/orders";
        const string profiles = "/api/customer/measurements";
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync(host, settings, buyer)).Status);
        var defaults = Read<MeasurementSettings>(await App.GetAsync(host, settings, owner));
        Assert.Equal("in", defaults.Unit);
        Assert.False(defaults.ReviewNeeded);
        Assert.NotEmpty(defaults.Templates);
        var update = defaults with { Unit = "cm", Templates = [new("Shirt", ["Chest"], null), new("Top", ["chest"], null)] };
        var saved = Read<MeasurementSettings>(await App.PutAsync(host, settings, update, owner));
        Assert.False(saved.ReviewNeeded);
        Assert.Single(saved.Fields);
        Assert.Equal(HttpStatusCode.Conflict, (await App.PutAsync(host, settings, update, owner)).Status);
        var values = new MeasurementInput("", "in", new() { ["Chest"] = 31.125m }, "Ada Obi");
        var profile = Read<MeasurementView>(await App.PostAsync(host, profiles, values, buyer));
        var confirmed = Read<MeasurementView>(await App.PutAsync(host, $"{profiles}/{profile.Id}",
            values with { Confirm = true, ExpectedConfirmation = profile.ConfirmedAtUtc }, buyer));
        Assert.Empty(confirmed.History);
        Assert.Equal(HttpStatusCode.Conflict, (await App.PutAsync(host, $"{profiles}/{profile.Id}",
            values with { ExpectUndated = true }, buyer)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await App.PutAsync(host, $"{profiles}/{profile.Id}", values with { Confirm = true }, buyer)).Status);
        var shirt = await PublishAsync(host, owner, StyleDetails.Empty with { Name = "Family shirt", Price = 6500, RequiredMeasurements = ["Chest"] });
        var cart = Read<CartView>(await App.PostAsync(host, Items,
            new { styleId = shirt.Id, quantity = 1, profileId = profile.Id }, buyer, cookieGuard: true));
        var line = Assert.Single(cart.Items);
        Assert.Equal(31.125m, line.Measurements["Chest"]);
        var deferred = Read<CartView>(await App.SendAsync(HttpMethod.Put, host, $"{Items}/{line.Id}",
            new { quantity = 1, profileId = profile.Id, defer = true, expectedRevision = cart.Revision }, buyer, cookieGuard: true));
        var family = Assert.Single(deferred.Items);
        Assert.Equal("Ada Obi", family.Wearer);
        Assert.True(family.Defer);
        Assert.Empty(family.Measurements);
        var changed = Read<MeasurementView>(await App.PutAsync(host, $"{profiles}/{profile.Id}",
            values with { Unit = "cm", Values = new() { ["Chest"] = 90 } }, buyer));
        Assert.Equal(31.125m, Assert.Single(changed.History).Values["Chest"]);
        Assert.Equal("in", changed.History[0].Unit);
        Assert.NotNull(changed.ConfirmedAtUtc);
        var customer = Read<CustomerEntry>(await App.PostAsync(host, customers, new { name = "Bola", unit = "cm" }, owner));
        string path = $"{customers}/{customer.Id}/wearers";
        var wearer = Read<MeasurementView>(await App.PostAsync(host, path, values, owner));
        var due = new DateOnly(2099, 5, 6);
        var request = new WalkInOrderInput(Guid.NewGuid(), customer.Id,
            [new("Shirt", 5000, due, null, wearer.Id, ["Chest", "Sleeve"], "customer")]);
        var order = Read<OrderSummary>(await App.PostAsync(host, orders, request, owner));
        await App.PutAsync(host, $"{path}/{wearer.Id}", values with { Wearer = "New Name", Values = [] }, owner);
        var detail = Read<OrderView>(await App.GetAsync(host, $"{orders}/{order.Id}", owner));
        Assert.Equal("Ada Obi", detail.Items[0].Wearer);
        Assert.Equal(31.125m, detail.Items[0].Measurements["Chest"]);
        string garment = $"{orders}/{order.Id}/garments/0";
        var receipt = new PreparationInput(detail.Revision, "Ada Obi", ["Chest"], values.Values, "in", "customer", true,
            new("Linen", "Blue", 3, "yards", null, 1, "stored", []), null);
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PutAsync(host, garment, receipt with { FabricProvider = "tailor" }, owner)).Status);
        var result = Read<OrderView>(await App.PutAsync(host, garment, receipt, owner));
        var preparation = Assert.Single(result.Garments).Preparation!;
        Assert.NotNull(preparation.ReceivedAtUtc);
        Assert.NotNull(preparation.ReceivedBy);
        Assert.Equal("stored", preparation.Fabric!.Disposition);
        Assert.Equal(HttpStatusCode.Conflict, (await App.PutAsync(host, garment, receipt, owner)).Status);
        var other = await App.OnboardTenantAsync("Second Studio");
        string otherHost = other.Subdomain + ".localhost";
        string otherOwner = (await App.LoginAsync(otherHost, other.Owner)).AccessToken;
        Assert.Equal("in", Read<MeasurementSettings>(await App.GetAsync(otherHost, settings, otherOwner)).Unit);
        Assert.Equal(HttpStatusCode.NotFound, (await App.PostAsync(otherHost, path, values, otherOwner)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await App.PutAsync(otherHost, garment, receipt, otherOwner)).Status);
    }

    [Fact]
    public async Task PhaseThreeUpgradePreservesMeasuredCartAndOnlyRequestsOneSettingsReview()
    {
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, shop.Owner)).AccessToken;
        string buyer = (await App.LoginAsync(host, await App.RegisterCustomerAsync(host))).AccessToken;
        var shirt = await PublishAsync(host, owner, StyleDetails.Empty with
        {
            Name = "Legacy shirt", Price = 18000, RequiredMeasurements = ["Chest"]
        });
        var profile = Read<MeasurementView>(await App.PostAsync(host, "/api/customer/measurements",
            new { name = "Work", unit = "cm", values = new { Chest = 81.28m } }, buyer));
        var cart = Read<CartView>(await App.PostAsync(host, Items,
            new { styleId = shirt.Id, quantity = 2, profileId = profile.Id, instructions = "Add a pocket" }, buyer, cookieGuard: true));
        var line = Assert.Single(cart.Items);
        Assert.Equal(81.28m, line.Measurements["Chest"]);

        // Recreate the pre-order schema in this test's disposable database, including the old style JSON.
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.GetService<IMigrator>().MigrateAsync("20261216090000_NigerianLocations");
        await db.Database.ExecuteSqlRawAsync("""
            UPDATE "CatalogStyles" SET
                "PublishedJson" = ("PublishedJson"::jsonb - 'fabricProvider' - 'FabricProvider')::text,
                "DraftJson" = ("DraftJson"::jsonb - 'fabricProvider' - 'FabricProvider')::text
            """);
        await db.Database.MigrateAsync();

        const string settings = "/api/backoffice/measurement-settings";
        const string orders = "/api/backoffice/orders";
        var defaults = Read<MeasurementSettings>(await App.GetAsync(host, settings, owner));
        Assert.True(defaults.ReviewNeeded);
        Assert.Equal("in", defaults.Unit);
        Assert.Equal(3, defaults.Templates.Length);
        var payments = Read<PaymentDashboard>(await App.GetAsync(host, orders + "/payments", owner));
        Assert.True(payments.Settings.Enabled);
        Assert.Null(payments.Settings.DefaultPercent);
        var methods = Read<FulfillmentSettings>(await App.GetAsync(host, orders + "/fulfillment", owner));
        Assert.True(methods.Pickup);
        Assert.False(methods.Delivery);
        Read<MeasurementSettings>(await App.PutAsync(host, settings, defaults, owner));
        await db.Database.MigrateAsync();
        var reviewed = Read<MeasurementSettings>(await App.GetAsync(host, settings, owner));
        Assert.False(reviewed.ReviewNeeded);
        Assert.Equal(defaults.Templates.Select(t => t.Name), reviewed.Templates.Select(t => t.Name));
        var restored = Read<CartView>(await App.GetAsync(host, Cart, buyer));
        Assert.Equal(36000, restored.Total);
        var item = Assert.Single(restored.Items);
        Assert.Equal(line.Id, item.Id);
        Assert.Equal(profile.Id, item.ProfileId);
        Assert.Equal("cm", item.Unit);
        Assert.Equal(81.28m, item.Measurements["Chest"]);
        Assert.Equal("Add a pocket", item.Instructions);
        Assert.Equal("undecided", item.FabricProvider);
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
