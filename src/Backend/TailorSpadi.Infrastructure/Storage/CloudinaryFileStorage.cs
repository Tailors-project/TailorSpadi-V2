using System.Net;
using System.Security.Cryptography;
using System.Text;
using TailorSpadi.Application.Abstractions;

namespace TailorSpadi.Infrastructure.Storage;

public sealed class CloudinaryFileStorage(HttpClient http, string cloud, string apiKey, string secret) : IFileStorage
{
    public async Task SaveAsync(string key, byte[] content, CancellationToken cancellationToken)
    {
        var fields = SignedFields(key, "overwrite");
        using var form = new MultipartFormDataContent();
        foreach (var field in fields)
        {
            form.Add(new StringContent(field.Value), field.Key);
        }

        form.Add(new ByteArrayContent(content), "file", Path.GetFileName(key));
        await PostAsync("upload", form, cancellationToken);
    }

    public async Task<byte[]?> ReadAsync(string key, CancellationToken cancellationToken)
    {
        ValidateKey(key);
        string signature = Convert.ToBase64String(Digest(key))[..8].Replace('+', '-').Replace('/', '_');
        var url = $"https://res.cloudinary.com/{cloud}/image/authenticated/s--{signature}--/{key}";
        using var response = await http.GetAsync(url, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        using var form = new FormUrlEncodedContent(SignedFields(key, "invalidate"));
        await PostAsync("destroy", form, cancellationToken);
    }

    private async Task PostAsync(string action, HttpContent content, CancellationToken cancellationToken)
    {
        var url = $"https://api.cloudinary.com/v1_1/{cloud}/image/{action}";
        using var response = await http.PostAsync(url, content, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private SortedDictionary<string, string> SignedFields(string key, string flag)
    {
        ValidateKey(key);
        var fields = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            [flag] = "true",
            ["public_id"] = key[..key.LastIndexOf('.')],
            ["timestamp"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["type"] = "authenticated"
        };
        string payload = string.Join("&", fields.Select(pair => $"{pair.Key}={pair.Value}"));
        fields["signature"] = Convert.ToHexStringLower(Digest(payload));
        fields["api_key"] = apiKey;
        return fields;
    }

    private byte[] Digest(string payload) => SHA256.HashData(Encoding.UTF8.GetBytes(payload + secret));

    private static void ValidateKey(string key)
    {
        if (!(key.EndsWith(".webp", StringComparison.Ordinal) || key.EndsWith(".png", StringComparison.Ordinal))
            || key.Split('/').Any(segment => segment.Length == 0 || segment.StartsWith('.'))
            || key.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('/' or '-' or '_' or '.')))
        {
            throw new ArgumentException("Invalid image storage key.", nameof(key));
        }
    }
}
