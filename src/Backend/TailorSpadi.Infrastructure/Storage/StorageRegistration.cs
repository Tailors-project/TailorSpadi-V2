using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TailorSpadi.Application.Abstractions;

namespace TailorSpadi.Infrastructure.Storage;

internal static class StorageRegistration
{
    internal static void AddFileStorage(this IServiceCollection services, IConfiguration configuration)
    {
        string provider = configuration["Storage:Provider"] ?? "Local";
        if (provider.Equals("Local", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IFileStorage, LocalFileStorage>();
            return;
        }

        if (!provider.Equals("Cloudinary", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Storage:Provider must be Local or Cloudinary.");
        }

        var section = configuration.GetSection("Storage:Cloudinary");
        string Required(string name) => !string.IsNullOrWhiteSpace(section[name])
            ? section[name]!
            : throw new InvalidOperationException($"Configure Storage:Cloudinary:{name}.");

        string cloud = Required("CloudName");
        if (!cloud.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
        {
            throw new InvalidOperationException("Invalid Cloudinary cloud name.");
        }

        string apiKey = Required("ApiKey");
        string secret = Required("ApiSecret");
        services.AddHttpClient("Cloudinary").RemoveAllLoggers();
        services.AddTransient<IFileStorage>(sp => new CloudinaryFileStorage(
            sp.GetRequiredService<IHttpClientFactory>().CreateClient("Cloudinary"), cloud, apiKey, secret));
    }
}
