using System.Net;
using System.Security.Cryptography;
using System.Text;
using TailorSpadi.Infrastructure.Storage;

namespace TailorSpadi.IntegrationTests;

public sealed class CloudinaryFileStorageTests
{
    private const string Key = "styles/tenant/style/photo.webp";

    [Fact]
    public async Task UploadAndDestroyUseSignedAuthenticatedAssetId()
    {
        var actions = new List<string>();
        using var client = new HttpClient(new Handler(async request =>
        {
            var action = request.RequestUri!.Segments.Last();
            actions.Add(action);
            Dictionary<string, string> fields = [];
            if (request.Content is MultipartFormDataContent multipart)
            {
                foreach (var part in multipart)
                {
                    var name = part.Headers.ContentDisposition!.Name!.Trim('"');
                    if (name == "file")
                    {
                        Assert.Equal(new byte[] { 1, 2 }, await part.ReadAsByteArrayAsync());
                    }
                    else
                    {
                        fields.Add(name, await part.ReadAsStringAsync());
                    }
                }
            }
            else
            {
                fields = (await request.Content!.ReadAsStringAsync()).Split('&')
                    .Select(pair => pair.Split('=')).ToDictionary(pair => pair[0], pair => Uri.UnescapeDataString(pair[1]));
            }

            string flag = action == "upload" ? "overwrite" : "invalidate";
            Assert.Equal("styles/tenant/style/photo", fields["public_id"]);
            Assert.Equal("authenticated", fields["type"]);
            Assert.Equal("true", fields[flag]);
            Assert.Equal("example-key", fields["api_key"]);
            string signed = $"{flag}=true&public_id=styles/tenant/style/photo&timestamp={fields["timestamp"]}&type=authenticatedexample-secret";
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(signed))), fields["signature"]);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }));
        var storage = new CloudinaryFileStorage(client, "example", "example-key", "example-secret");
        await storage.SaveAsync(Key, [1, 2], default);
        await storage.DeleteAsync(Key, default);
        Assert.Equal(new[] { "upload", "destroy" }, actions);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Unauthorized)]
    public async Task ReadUsesSignedDeliveryAndDistinguishesMissingFromFailure(HttpStatusCode status)
    {
        using var client = new HttpClient(new Handler(request =>
        {
            Assert.Equal("https://res.cloudinary.com/example/image/authenticated/s---L4_b6ap--/" + Key, request.RequestUri!.AbsoluteUri);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new ByteArrayContent([3, 5]) });
        }));
        var storage = new CloudinaryFileStorage(client, "example", "example-key", "example-secret");
        if (status == HttpStatusCode.Unauthorized)
        {
            await Assert.ThrowsAsync<HttpRequestException>(() => storage.ReadAsync(Key, default));
            return;
        }

        byte[]? expected = status == HttpStatusCode.OK ? [3, 5] : null;
        Assert.Equal(expected, await storage.ReadAsync(Key, default));
    }

    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handle) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => handle(request);
    }
}
