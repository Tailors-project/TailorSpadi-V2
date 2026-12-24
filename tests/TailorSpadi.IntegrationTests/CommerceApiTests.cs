using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TailorSpadi.Application.Features.Catalog;
using TailorSpadi.Domain.Catalog;
using TailorSpadi.IntegrationTests.Support;

namespace TailorSpadi.IntegrationTests;

public sealed class CommerceApiTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    private static readonly Dictionary<string, string> Navy = new() { ["Color"] = "Navy" };

    [Fact]
    public async Task GuestMergeCombinesOnlyMatchingItemsAndConsumesCookieOnce()
    {
        var tenant = await App.OnboardTenantAsync();
        string host = tenant.Subdomain + ".localhost";
        string token = (await App.LoginAsync(host, tenant.Owner)).AccessToken;
        Guid style = await PublishShirtAsync(tenant.TenantId);
        var plain = new { styleId = style, options = Navy, quantity = 1 };
        var refused = await App.PostAsync(host, "/api/cart/items", plain);
        Assert.Equal(HttpStatusCode.Forbidden, refused.Status);

        var guest = await App.PostAsync(host, "/api/cart/items", plain, cookieGuard: true);
        Assert.Equal(HttpStatusCode.OK, guest.Status);
        string cookieName = guest.SetCookie("__Host-ts_guest_cart") is null ? "ts_guest_cart" : "__Host-ts_guest_cart";
        string cookie = cookieName + "=" + guest.SetCookie(cookieName);
        Assert.Equal(12500m, guest.Json.GetProperty("total").GetDecimal());
        await App.PostAsync(host, "/api/cart/items", new { styleId = style, options = Navy, quantity = 2 }, token, cookieGuard: true);
        await App.PostAsync(host, "/api/cart/items", new { styleId = style, options = Navy, quantity = 1, instructions = "Chest pocket" }, cookie: cookie, cookieGuard: true);

        var merges = await Task.WhenAll(
            App.PostAsync(host, "/api/cart/merge", bearer: token, cookie: cookie, cookieGuard: true),
            App.PostAsync(host, "/api/cart/merge", bearer: token, cookie: cookie, cookieGuard: true));
        Assert.All(merges, response => Assert.Equal(HttpStatusCode.OK, response.Status));
        var merged = merges[0];
        Assert.Equal(HttpStatusCode.OK, merged.Status);
        Assert.Equal(4, merged.Json.GetProperty("quantity").GetInt32());
        Assert.Equal(2, merged.Json.GetProperty("items").GetArrayLength());
        Assert.Equal(3, merged.Json.GetProperty("items")[0].GetProperty("quantity").GetInt32());
        Assert.Equal(guest.Json.GetProperty("items")[0].GetProperty("id").GetGuid(),
            merged.Json.GetProperty("items")[0].GetProperty("mergedLineIds")[0].GetGuid());
        Assert.Equal(50000m, merged.Json.GetProperty("total").GetDecimal());

        var retry = await App.PostAsync(host, "/api/cart/merge", bearer: token, cookie: cookie, cookieGuard: true);
        Assert.Equal(4, retry.Json.GetProperty("quantity").GetInt32());
        var guestAfterMerge = await App.SendAsync(HttpMethod.Get, host, "/api/cart", cookie: cookie);
        Assert.Empty(guestAfterMerge.Json.GetProperty("items").EnumerateArray());
        Assert.NotEqual(guest.SetCookie(cookieName), guestAfterMerge.SetCookie(cookieName));
        var other = await App.OnboardTenantAsync("Second Studio");
        string otherHost = other.Subdomain + ".localhost";
        await App.PostAsync(otherHost, "/api/auth/join", new { email = tenant.Owner.Email, password = tenant.Owner.Password });
        string otherToken = (await App.LoginAsync(otherHost, tenant.Owner)).AccessToken;
        var otherCart = await App.GetAsync(otherHost, "/api/cart", otherToken);
        Assert.Empty(otherCart.Json.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task MergeKeepsOverflowOnAnotherLineAndCombinesOnlyWhereItFits()
    {
        var tenant = await App.OnboardTenantAsync();
        string host = tenant.Subdomain + ".localhost";
        string token = (await App.LoginAsync(host, tenant.Owner)).AccessToken;
        Guid style = await PublishShirtAsync(tenant.TenantId);
        var saved = await App.PostAsync(host, "/api/cart/items",
            new { styleId = style, quantity = 999 }, token, cookieGuard: true);
        Assert.Equal(HttpStatusCode.OK, saved.Status);
        var guest = await App.PostAsync(host, "/api/cart/items",
            new { styleId = style, quantity = 500 }, cookieGuard: true);
        string cookieName = guest.SetCookie("__Host-ts_guest_cart") is null ? "ts_guest_cart" : "__Host-ts_guest_cart";
        string cookie = cookieName + "=" + guest.SetCookie(cookieName);
        var second = await App.PostAsync(host, "/api/cart/items",
            new { styleId = style, quantity = 499 }, cookie: cookie, cookieGuard: true);
        Assert.Equal(HttpStatusCode.OK, second.Status);

        var merged = await App.PostAsync(host, "/api/cart/merge", bearer: token, cookie: cookie, cookieGuard: true);
        Assert.Equal(HttpStatusCode.OK, merged.Status);
        var items = merged.Json.GetProperty("items");
        Assert.Equal(2, items.GetArrayLength());
        Assert.Equal(999, items[0].GetProperty("quantity").GetInt32());
        Assert.Equal(999, items[1].GetProperty("quantity").GetInt32());
        Assert.Equal(guest.Json.GetProperty("items")[0].GetProperty("id").GetGuid(), items[1].GetProperty("id").GetGuid());
        Assert.Equal(second.Json.GetProperty("items")[1].GetProperty("id").GetGuid(),
            items[1].GetProperty("mergedLineIds")[0].GetGuid());
        var retry = await App.PostAsync(host, "/api/cart/merge", bearer: token, cookie: cookie, cookieGuard: true);
        Assert.Equal(1998, retry.Json.GetProperty("quantity").GetInt32());
    }

    [Fact]
    public async Task CartRechecksPriceOptionsAndPublicationAndKeepsLineEditsIndependent()
    {
        var tenant = await App.OnboardTenantAsync();
        string host = tenant.Subdomain + ".localhost";
        string token = (await App.LoginAsync(host, tenant.Owner)).AccessToken;
        Guid style = await PublishShirtAsync(tenant.TenantId);
        var added = await App.PostAsync(host, "/api/cart/items",
            new { styleId = style, options = Navy, quantity = 2, instructions = "Left pocket" }, token, cookieGuard: true);
        Guid line = added.Json.GetProperty("items")[0].GetProperty("id").GetGuid();
        var split = await App.PostAsync(host, $"/api/cart/items/{line}/split", bearer: token, cookieGuard: true);
        Assert.Equal(2, split.Json.GetProperty("items").GetArrayLength());
        Assert.Equal(2, split.Json.GetProperty("quantity").GetInt32());
        var staleEdit = new { options = Navy, quantity = 5, expectedRevision = added.Json.GetProperty("revision").GetInt64() };
        var conflict = await App.SendAsync(HttpMethod.Put, host, $"/api/cart/items/{line}", staleEdit, token, cookieGuard: true);
        Assert.Equal("cart_changed", conflict.Code);

        var duplicate = await App.PostAsync(host, $"/api/cart/items/{line}/duplicate", bearer: token, cookieGuard: true);
        Assert.Equal(3, duplicate.Json.GetProperty("quantity").GetInt32());
        Assert.Equal("", duplicate.Json.GetProperty("items")[2].GetProperty("instructions").GetString());
        var removed = await App.SendAsync(HttpMethod.Delete, host, $"/api/cart/items/{line}", bearer: token, cookieGuard: true);
        Assert.Equal(2, removed.Json.GetProperty("quantity").GetInt32());
        var restored = await App.PostAsync(host, $"/api/cart/items/{line}/restore", bearer: token, cookieGuard: true);
        Assert.Equal("Left pocket", restored.Json.GetProperty("items")[0].GetProperty("instructions").GetString());

        await ReviseShirtAsync(style, price: 14000, navyAvailable: false);
        var changed = await App.GetAsync(host, "/api/cart", token);
        var first = changed.Json.GetProperty("items")[0];
        Assert.Equal(12500m, first.GetProperty("acceptedPrice").GetDecimal());
        Assert.Equal(14000m, first.GetProperty("currentPrice").GetDecimal());
        Assert.True(first.GetProperty("priceChanged").GetBoolean());
        Assert.True(first.GetProperty("isAvailable").GetBoolean());
        Assert.Equal(0m, changed.Json.GetProperty("total").GetDecimal());

        var replacement = new
        {
            options = new Dictionary<string, string> { ["Color"] = "Cream" },
            quantity = 1,
            instructions = "Left pocket",
            acceptPrice = 14000
        };
        var updated = await App.SendAsync(HttpMethod.Put, host, $"/api/cart/items/{line}", replacement, token, cookieGuard: true);
        Assert.Equal(HttpStatusCode.OK, updated.Status);
        Assert.Equal(14000m, updated.Json.GetProperty("total").GetDecimal());

        await App.WithDbAsync(async db =>
        {
            var row = await db.CatalogStyles.IgnoreQueryFilters().SingleAsync(row => row.Id == style);
            row.Unpublish(DateTime.UtcNow);
            await db.SaveChangesAsync();
        });
        var hidden = await App.GetAsync(host, "/api/cart", token);
        Assert.Equal(0m, hidden.Json.GetProperty("total").GetDecimal());
        Assert.Equal(3, hidden.Json.GetProperty("items").GetArrayLength());
        Assert.All(hidden.Json.GetProperty("items").EnumerateArray(), item => Assert.False(item.GetProperty("isAvailable").GetBoolean()));
    }

    [Fact]
    public async Task CustomerOwnsGlobalProfilesAndAddressesAndWalkInDetailsStayInTheirShop()
    {
        var first = await App.OnboardTenantAsync();
        string host = first.Subdomain + ".localhost";
        string owner = (await App.LoginAsync(host, first.Owner)).AccessToken;
        var second = await App.OnboardTenantAsync("Other Studio");
        string secondHost = second.Subdomain + ".localhost";
        string secondOwner = (await App.LoginAsync(secondHost, second.Owner)).AccessToken;
        await App.PostAsync(secondHost, "/api/auth/join", new { email = first.Owner.Email, password = first.Owner.Password });
        string secondToken = (await App.LoginAsync(secondHost, first.Owner)).AccessToken;
        var measure = new { name = "My size", unit = "in", values = new { Chest = 38, Waist = 32 } };
        var saved = await App.PostAsync(host, "/api/customer/measurements", measure, owner);
        Guid profile = saved.Json.GetProperty("id").GetGuid();
        var address = new { label = "Home", line1 = "1 Green Road", city = "Ikeja", state = "Lagos", country = "Nigeria" };
        var savedAddress = await App.PostAsync(host, "/api/customer/addresses", address, owner);
        Guid addressId = savedAddress.Json.GetProperty("id").GetGuid();
        var reusable = await App.GetAsync(secondHost, "/api/customer/measurements", secondToken);
        Assert.Equal(profile, reusable.Json[0].GetProperty("id").GetGuid());

        string email = TestApp.NewEmail("shopper");
        Assert.Equal(HttpStatusCode.Created, (await App.PostAsync(host, "/api/auth/register-customer", TestApp.RegisterBody(email))).Status);
        string shopper = (await App.LoginAsync(host, new(email, TestApp.StrongPassword))).AccessToken;
        Assert.Equal(HttpStatusCode.NotFound,
            (await App.PutAsync(host, $"/api/customer/measurements/{profile}", measure, shopper)).Status);
        Assert.Equal(HttpStatusCode.NotFound,
            (await App.SendAsync(HttpMethod.Delete, host, $"/api/customer/addresses/{addressId}", bearer: shopper)).Status);

        var style = await PublishShirtAsync(first.TenantId);
        var item = new { styleId = style, quantity = 1, options = Navy, profileId = profile };
        Assert.Equal(HttpStatusCode.NotFound, (await App.PostAsync(host, "/api/cart/items", item, shopper, cookieGuard: true)).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await App.PostAsync(host, "/api/cart/items", item, cookieGuard: true)).Status);
        var cart = await App.PostAsync(host, "/api/cart/items", item, owner, cookieGuard: true);
        var selected = cart.Json.GetProperty("items")[0].GetProperty("measurements");
        Assert.Equal(38, selected.GetProperty("Chest").GetInt32());
        Assert.False(selected.TryGetProperty("Waist", out _));

        var walkIn = new { name = "Maya Walk In", unit = "cm", measurements = new Dictionary<string, decimal> { ["Waist"] = 82 }, phone = "", email = "" };
        Assert.Equal(HttpStatusCode.Forbidden, (await App.PostAsync(host, "/api/backoffice/customers", walkIn, shopper)).Status);
        var contact = await App.PostAsync(host, "/api/backoffice/customers", walkIn, owner);
        var contactId = contact.Json.GetProperty("id").GetGuid();
        var directory = await App.GetAsync(host, "/api/backoffice/customers?search=Maya", owner);
        Assert.Equal(contactId, directory.Json[0].GetProperty("id").GetGuid());
        string detailPath = $"/api/backoffice/customers/walk-in/{contactId}";
        var detail = await App.GetAsync(host, detailPath, owner);
        Assert.Equal(HttpStatusCode.OK, detail.Status);
        Assert.Equal(82, detail.Json.GetProperty("measurements").GetProperty("Waist").GetInt32());
        Assert.Equal(HttpStatusCode.Forbidden, (await App.GetAsync(host, detailPath, shopper)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await App.GetAsync(secondHost, detailPath, secondOwner)).Status);
        var members = await App.GetAsync(host, "/api/backoffice/customers?search=" + Uri.EscapeDataString(email), owner);
        var memberId = members.Json[0].GetProperty("id").GetGuid();
        string memberPath = $"/api/backoffice/customers/member/{memberId}";
        var member = await App.GetAsync(host, memberPath, owner);
        Assert.Equal(email, member.Str("email"));
        Assert.Empty(member.Json.GetProperty("measurements").EnumerateObject());
        Assert.Equal(HttpStatusCode.NotFound, (await App.GetAsync(secondHost, memberPath, secondOwner)).Status);
        var otherDirectory = await App.GetAsync(secondHost, "/api/backoffice/customers?search=Maya", secondOwner);
        Assert.Empty(otherDirectory.Json.EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await App.PutAsync(secondHost, $"/api/backoffice/customers/{contactId}", walkIn, secondOwner)).Status);

        var edited = await App.PutAsync(host, "/api/customer/profile", new { firstName = "Ada", lastName = "Newname", phone = "" }, owner);
        Assert.Equal(first.Owner.Email, edited.Str("email"));
        var personal = await App.GetAsync(secondHost, "/api/customer/profile", secondToken);
        Assert.Equal("Newname", personal.Str("lastName"));
        Assert.Equal(HttpStatusCode.NoContent,
            (await App.SendAsync(HttpMethod.Delete, secondHost, $"/api/customer/addresses/{addressId}", bearer: secondToken)).Status);
        Assert.Empty((await App.GetAsync(host, "/api/customer/addresses", owner)).Json.EnumerateArray());

        Assert.Equal(HttpStatusCode.NoContent,
            (await App.SendAsync(HttpMethod.Delete, secondHost, $"/api/customer/measurements/{profile}", bearer: secondToken)).Status);
        var afterDeletion = (await App.GetAsync(host, "/api/cart", owner)).Json.GetProperty("items")[0];
        Assert.Equal(JsonValueKind.Null, afterDeletion.GetProperty("profileId").ValueKind);
        Assert.Equal("Chest", afterDeletion.GetProperty("missingMeasurements")[0].GetString());
        Assert.Empty(afterDeletion.GetProperty("measurements").EnumerateObject());
    }

    private async Task<Guid> PublishShirtAsync(Guid tenantId)
    {
        var style = new CatalogStyle { TenantId = tenantId };
        Publish(style, 12500, true);
        await App.WithDbAsync(async db =>
        {
            db.CatalogStyles.Add(style);
            await db.SaveChangesAsync();
        });
        return style.Id;
    }

    private Task ReviseShirtAsync(Guid id, decimal price, bool navyAvailable) => App.WithDbAsync(async db =>
    {
        var style = await db.CatalogStyles.IgnoreQueryFilters().SingleAsync(s => s.Id == id);
        Publish(style, price, navyAvailable);
        await db.SaveChangesAsync();
    });

    private static void Publish(CatalogStyle style, decimal price, bool navyAvailable)
    {
        var details = StyleDetails.Empty with
        {
            Name = "Linen shirt",
            Price = price,
            RequiredMeasurements = ["Chest"],
            Options = [new StyleOption("Color", [new("Navy", navyAvailable, null), new("Cream", true, null)])]
        };
        style.SaveDraft(JsonSerializer.Serialize(details), details.Name, null, DateTime.UtcNow);
        style.Publish("linen-shirt", price, true, DateTime.UtcNow);
    }
}
