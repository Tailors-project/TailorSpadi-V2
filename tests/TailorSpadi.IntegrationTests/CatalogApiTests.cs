using System.Net;
using System.Text.Json;
using TailorSpadi.Application.Features.Catalog;
using TailorSpadi.Application.Features.Categories;
using TailorSpadi.IntegrationTests.Support;

namespace TailorSpadi.IntegrationTests;

public sealed class CatalogApiTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    private const string Manage = "/api/backoffice/catalog/styles";
    private const string Catalog = "/api/catalog/styles";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task DraftPublicationAndDiscardKeepLiveDataAndPhotosPrivate()
    {
        (string host, string token) = await CreateShopAsync("Needle and Thread");
        ManagedStyle draft = Read<ManagedStyle>(await App.PostAsync(host, Manage, bearer: token));
        string path = $"{Manage}/{draft.Id}";
        var revision = new { draft.Version };
        Assert.Equal(HttpStatusCode.BadRequest, (await App.PostAsync(host, path + "/publish", revision, token)).Status);

        ImageReceipt upload = Read<ImageReceipt>(await App.UploadAsync(host, path + "/photos", TestImages.Png(), "dress.png", "image/png", token));
        string photo = $"/{draft.Id}/photos/{upload.Id}";
        Assert.Equal(HttpStatusCode.NotFound, (await App.GetAsync(host, Catalog + photo)).Status);
        Assert.Equal(HttpStatusCode.OK, (await App.GetAsync(host, Manage + photo, token)).Status);
        StyleDetails details = StyleDetails.Empty with { Name = "Linen shirt", Price = 18000, Photos = [new(upload.Id, "Linen shirt", 50, 30)] };
        draft = await SaveAsync(host, token, draft, details);
        Assert.Equal(0, Read<CatalogPage<PublicStyle>>(await App.GetAsync(host, Catalog)).Total);
        ManagedStyle live = Read<ManagedStyle>(await App.PostAsync(host, path + "/publish", new { draft.Version }, token));
        string publicPath = Catalog + "/" + live.Slug;
        ApiResult publicPhoto = await App.GetAsync(host, Catalog + photo);
        Assert.Equal(HttpStatusCode.OK, publicPhoto.Status);
        Assert.Equal("image/webp", publicPhoto.Response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(18000m, Read<PublicStyle>(await App.GetAsync(host, publicPath)).Details.Price);

        ManagedStyle edited = await SaveAsync(host, token, live, details with { Name = "Unreleased name", Price = 20000, Photos = [] });
        Assert.Equal("pending", edited.Status);
        Assert.Equal(18000m, Read<PublicStyle>(await App.GetAsync(host, publicPath)).Details.Price);
        Assert.Equal(HttpStatusCode.OK, (await App.GetAsync(host, Catalog + photo)).Status);
        ManagedStyle restored = Read<ManagedStyle>(await App.PostAsync(host, path + "/discard", new { edited.Version }, token));
        Assert.Equal("published", restored.Status);
        Assert.Equal(details.Name, restored.Draft.Name);
        Assert.Equal(HttpStatusCode.Conflict, (await App.PutAsync(host, path, new { edited.Version, details }, token)).Status);

        await App.PostAsync(host, path + "/unpublish", new { restored.Version }, token);
        Assert.Equal(HttpStatusCode.NotFound, (await App.GetAsync(host, publicPath)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await App.GetAsync(host, Catalog + photo)).Status);
        Assert.Equal(0, Read<CatalogPage<PublicStyle>>(await App.GetAsync(host, Catalog)).Total);
    }

    [Fact]
    public async Task OwnersCanReuseSlugsButCannotManageAnotherShopsStylesOrPhotos()
    {
        (string firstHost, string firstToken) = await CreateShopAsync("Shop one");
        (string secondHost, string secondToken) = await CreateShopAsync("Shop two");
        ManagedStyle first = await PublishAsync(firstHost, firstToken, StyleDetails.Empty with { Name = "Senator", Price = 51000 });
        ManagedStyle second = await PublishAsync(secondHost, secondToken, StyleDetails.Empty with { Name = "Senator", Price = 23000 });
        Assert.Equal(first.Slug, second.Slug);
        Assert.Equal(first.Id, Read<PublicStyle>(await App.GetAsync(firstHost, Catalog + "/" + first.Slug)).Id);
        Assert.Equal(second.Id, Read<PublicStyle>(await App.GetAsync(secondHost, Catalog + "/" + second.Slug)).Id);
        Assert.Equal(HttpStatusCode.NotFound, (await App.GetAsync(secondHost, $"{Manage}/{first.Id}", secondToken)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await App.UploadAsync(secondHost, $"{Manage}/{first.Id}/photos",
            TestImages.Png(), "image.png", "image/png", secondToken)).Status);
        Account customer = await App.RegisterCustomerAsync(firstHost);
        Session session = await App.LoginAsync(firstHost, customer);
        Assert.Equal(HttpStatusCode.Forbidden, (await App.PostAsync(firstHost, Manage, bearer: session.AccessToken)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await App.GetAsync("localhost", Catalog)).Status);
    }

    [Fact]
    public async Task ShopGalleryFindsOlderPhotosAndIgnoresDraftOnlyUploads()
    {
        const string gallery = "/api/catalog/gallery";
        (string host, string token) = await CreateShopAsync("Gallery studio");
        var details = StyleDetails.Empty with { Name = "Linen shirt", Price = 18000 };
        var shirt = await PublishAsync(host, token, details);
        string path = $"{Manage}/{shirt.Id}";
        var photo = Read<ImageReceipt>(await App.UploadAsync(host, path + "/photos", TestImages.Png(), "shirt.png", "image/png", token));
        var edited = await SaveAsync(host, token, shirt, details with { Photos = [new(photo.Id, "Front", 50, 50)] });
        Assert.Empty(Read<PublicStyle[]>(await App.GetAsync(host, gallery)));
        var published = Read<ManagedStyle>(await App.PostAsync(host, path + "/publish", new { edited.Version }, token));
        await SaveAsync(host, token, published, details);
        for (int i = 0; i < 12; i++)
        {
            await PublishAsync(host, token, details with { Name = $"Plain tunic {i}" });
        }

        var page = Read<CatalogPage<PublicStyle>>(await App.GetAsync(host, Catalog + "?pageSize=12"));
        Assert.DoesNotContain(page.Items, item => item.Id == shirt.Id);
        var pick = Assert.Single(Read<PublicStyle[]>(await App.GetAsync(host, gallery)));
        Assert.Equal(shirt.Id, pick.Id);
        Assert.Equal(photo.Id, Assert.Single(pick.Details.Photos).Id);
    }

    [Fact]
    public async Task CatalogFiltersUsePublishedDataAndFeaturedPosition()
    {
        (string host, string token) = await CreateShopAsync("Patterns");
        const string categories = "/api/backoffice/catalog/categories";
        CategoryDetails category = Read<CategoryDetails>(await App.PostAsync(host, categories, new CategoryInput("Shirts", true, 2), token));
        var details = StyleDetails.Empty with
        {
            Name = "Linen shirt",
            Price = 11000,
            CategoryId = category.Id,
            Options = [new("Color", [new("Navy", false, null), new("Cream", false, null)])]
        };
        ManagedStyle shirt = await PublishAsync(host, token, details);
        ManagedStyle other = await PublishAsync(host, token, details with { Name = "Wool coat", Price = 70000, CategoryId = null, Available = false });
        var add = await App.PostAsync(host, "/api/cart/items", new { styleId = shirt.Id, quantity = 1 }, token, cookieGuard: true);
        Assert.True(add.Json.GetProperty("items")[0].GetProperty("isAvailable").GetBoolean());
        var blocked = await App.PostAsync(host, "/api/cart/items", new { styleId = other.Id, quantity = 1 }, token, cookieGuard: true);
        Assert.Equal(HttpStatusCode.Conflict, blocked.Status);
        await App.PutAsync(host, $"{Manage}/{other.Id}/featured", new { other.Version, featuredOrder = 2 }, token);
        await App.PutAsync(host, $"{Manage}/{shirt.Id}/featured", new { shirt.Version, featuredOrder = 1 }, token);
        Assert.Equal(new[] { shirt.Id, other.Id }, Read<CatalogPage<PublicStyle>>(await App.GetAsync(host, Catalog + "?sort=featured")).Items.Select(s => s.Id));
        Assert.Equal(shirt.Id, Assert.Single(Read<CatalogPage<PublicStyle>>(await App.GetAsync(host, Catalog + "?available=true")).Items).Id);
        Assert.Equal(shirt.Id, Assert.Single(Read<CatalogPage<PublicStyle>>(await App.GetAsync(host, Catalog + $"?categoryId={category.Id}&search=LINEN")).Items).Id);
        var page = Read<CatalogPage<PublicStyle>>(await App.GetAsync(host, Catalog + "?sort=price-desc&pageSize=1&page=2"));
        Assert.Equal(2, page.Total);
        Assert.Equal(shirt.Id, Assert.Single(page.Items).Id);
        Assert.Equal(HttpStatusCode.Conflict, (await App.SendAsync(HttpMethod.Delete, host, $"{categories}/{category.Id}", bearer: token)).Status);
    }

    [Fact]
    public async Task PlatformCategoriesAreSharedAndReferencedCategoriesAreProtected()
    {
        const string manage = "/api/admin/catalog/categories";
        const string categories = "/api/catalog/categories";
        (string host, string owner) = await CreateShopAsync("Shared categories");
        var admin = await App.LoginAsync("localhost", await App.CreateAdminAsync(), "/api/admin/auth/login");
        var input = new CategoryInput("Ceremonial wear", true, 4);
        Assert.Contains(Read<CategoryDetails[]>(await App.GetAsync(host, categories)), c => c.Name == "Agbada" && c.Platform);
        Assert.True((await App.PostAsync(host, manage, input, owner)).Status is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized);
        var category = Read<CategoryDetails>(await App.PostAsync("localhost", manage, input, admin.AccessToken));
        string path = $"{manage}/{category.Id}";
        (string otherHost, _) = await CreateShopAsync("New shop");
        Assert.Contains(Read<CategoryDetails[]>(await App.GetAsync(otherHost, categories)), c => c.Id == category.Id);
        var style = await PublishAsync(host, owner, StyleDetails.Empty with { Name = "Wedding suit", Price = 20000, CategoryId = category.Id });
        Assert.Equal(style.Id, Assert.Single(Read<CatalogPage<PublicStyle>>(await App.GetAsync(host, Catalog + $"?categoryId={category.Id}")).Items).Id);
        Assert.Equal(HttpStatusCode.Conflict, (await App.SendAsync(HttpMethod.Delete, "localhost", path, bearer: admin.AccessToken)).Status);
        var updated = Read<CategoryDetails>(await App.PutAsync("localhost", path, input with { Name = "Formal wear", Active = false }, admin.AccessToken));
        Assert.Equal("Formal wear", updated.Name);
        Assert.DoesNotContain(Read<CategoryDetails[]>(await App.GetAsync(host, categories)), c => c.Id == category.Id);
        var unused = Read<CategoryDetails>(await App.PostAsync("localhost", manage, input, admin.AccessToken));
        Assert.Equal(HttpStatusCode.NoContent, (await App.SendAsync(HttpMethod.Delete, "localhost", $"{manage}/{unused.Id}", bearer: admin.AccessToken)).Status);
    }

    [Fact]
    public async Task DiscoverySpansShopsAndReadsOnlyTheirPublishedVersions()
    {
        const string feed = "/api/discover/styles";
        Assert.Empty(Read<DiscoveryStyle[]>(await App.GetAsync("localhost", feed)));
        (string first, string owner) = await CreateShopAsync("First studio");
        (string second, string other) = await CreateShopAsync("Second studio");
        var details = StyleDetails.Empty with { Name = "Published tunic", Price = 12000 };
        var tunic = await PublishAsync(first, owner, details);
        await SaveAsync(first, owner, tunic, details with { Name = "Private edit" });
        await App.PostAsync(first, Manage, bearer: owner);
        var dress = await PublishAsync(second, other, details with { Name = "Linen dress" });
        var styles = Read<DiscoveryStyle[]>(await App.GetAsync("localhost", feed));
        Assert.Equal(new[] { dress.Id, tunic.Id }, styles.Select(s => s.Id));
        Assert.Equal("Published tunic", styles[1].Name);
        Assert.Equal("First studio", styles[1].ShopName);
        Assert.Equal(HttpStatusCode.NotFound, (await App.GetAsync(first, feed)).Status);
        await App.PostAsync(second, $"{Manage}/{dress.Id}/unpublish", new { dress.Version }, other);
        Assert.Single(Read<DiscoveryStyle[]>(await App.GetAsync("localhost", feed)));
    }

    private async Task<(string Host, string Token)> CreateShopAsync(string name)
    {
        OnboardedTenant shop = await App.OnboardTenantAsync(name);
        string host = shop.Subdomain + ".localhost";
        return (host, (await App.LoginAsync(host, shop.Owner)).AccessToken);
    }

    private async Task<ManagedStyle> PublishAsync(string host, string token, StyleDetails details)
    {
        ManagedStyle draft = Read<ManagedStyle>(await App.PostAsync(host, Manage, bearer: token));
        ManagedStyle saved = await SaveAsync(host, token, draft, details);
        return Read<ManagedStyle>(await App.PostAsync(host, $"{Manage}/{draft.Id}/publish", new { saved.Version }, token));
    }

    private async Task<ManagedStyle> SaveAsync(string host, string token, ManagedStyle style, StyleDetails details) =>
        Read<ManagedStyle>(await App.PutAsync(host, $"{Manage}/{style.Id}", new { style.Version, details }, token));

    private static T Read<T>(ApiResult result)
    {
        Assert.Equal(HttpStatusCode.OK, result.Status);
        return JsonSerializer.Deserialize<T>(result.Body, Json)!;
    }
}
