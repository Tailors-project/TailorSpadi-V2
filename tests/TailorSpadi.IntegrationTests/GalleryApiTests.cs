using System.Net;
using TailorSpadi.IntegrationTests.Support;

namespace TailorSpadi.IntegrationTests;

public sealed class GalleryApiTests(PostgresFixture postgres) : DatabaseTestBase(postgres)
{
    [Fact]
    public async Task AdminUploadIsPublicAcrossShopsAndCanBeEditedAndRemoved()
    {
        const string manage = "/api/admin/style-gallery";
        var shop = await App.OnboardTenantAsync();
        string host = shop.Subdomain + ".localhost";
        var tailor = await App.LoginAsync(host, shop.Owner);
        Assert.True((await App.PostAsync(host, manage, bearer: tailor.AccessToken)).Status is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized);
        var admin = await App.LoginAsync("localhost", await App.CreateAdminAsync(), "/api/admin/auth/login");
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(TestImages.Png()), "file", "shirt.png");
        form.Add(new StringContent("Senator"), "name");
        form.Add(new StringContent("Ivory tunic"), "alt");
        form.Add(new StringContent("40"), "position");
        var upload = await App.SendAsync(HttpMethod.Post, "localhost", manage, bearer: admin.AccessToken, content: form);
        Assert.Equal(HttpStatusCode.OK, upload.Status);
        string id = upload.Str();
        var list = await App.GetAsync(host, "/api/style-gallery");
        Assert.Equal(4, list.Json.GetArrayLength());
        string image = list.Json.EnumerateArray().Single(s => s.GetProperty("id").GetString() == id).GetProperty("image").GetString()!;
        var photo = await App.GetAsync(host, image);
        Assert.Equal(HttpStatusCode.OK, photo.Status);
        Assert.Equal("image/webp", photo.Response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.OK, (await App.PutAsync("localhost", manage + "/" + id,
            new { name = "Ivory Senator", alt = "Full-length shirt", position = 1 }, admin.AccessToken)).Status);
        Assert.Equal("Ivory Senator", (await App.GetAsync(host, "/api/style-gallery")).Json[0].GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.OK, (await App.SendAsync(HttpMethod.Delete, "localhost", manage + "/" + id, bearer: admin.AccessToken)).Status);
        Assert.Equal(HttpStatusCode.NotFound, (await App.GetAsync(host, image)).Status);
    }
}
