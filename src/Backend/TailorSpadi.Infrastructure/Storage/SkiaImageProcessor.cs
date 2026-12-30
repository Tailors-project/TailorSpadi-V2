using Microsoft.Extensions.Options;
using SkiaSharp;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Options;
using TailorSpadi.Application.Security;

namespace TailorSpadi.Infrastructure.Storage;

/// <summary>
/// Accepts only content that really decodes as PNG, JPEG or WebP within the pixel budget, then re-encodes it
/// for the intended display size. Re-encoding drops metadata and trailing content.
/// </summary>
public sealed class SkiaImageProcessor(IOptions<StorageOptions> options, Application.Features.Tenants.PlatformPolicy? policy = null) : IImageProcessor
{
    public ProcessedImage ProcessLogo(byte[] content) =>
        Process(content, Math.Min(options.Value.LogoMaxEdge, 512), SKEncodedImageFormat.Png, 100, "image/png", ".png");

    public ProcessedImage ProcessGarmentPhoto(byte[] content) =>
        Process(content, options.Value.GarmentPhotoMaxEdge, SKEncodedImageFormat.Webp, policy?.Settings.Quality ?? 86, "image/webp", ".webp");

    public ProcessedImage ProcessFabricPhoto(byte[] content) =>
        Process(content, 480, SKEncodedImageFormat.Webp, Math.Min(80, policy?.Settings.Quality ?? 80), "image/webp", ".webp");

    private ProcessedImage Process(byte[] content, int maxEdge, SKEncodedImageFormat format, int quality, string contentType, string extension)
    {
        StorageOptions limits = options.Value;

        if (content.Length == 0)
        {
            throw new InvalidImageException("The file is empty.");
        }

        if (content.Length > limits.MaxLogoBytes || content.Length > policy?.Settings.UploadKb * 1024)
        {
            throw new InvalidImageException("The image is too large.");
        }

        if (ImageSniffer.Detect(content) is not { } detected || policy?.Settings.Formats.Contains(detected.ToString()) == false)
        {
            throw new InvalidImageException("Upload a PNG, JPEG or WebP image.");
        }

        using var input = new MemoryStream(content, writable: false);
        using SKCodec? codec = SKCodec.Create(input);
        if (codec is null)
        {
            throw new InvalidImageException("The image could not be read.");
        }

        if (codec.EncodedFormat is not (SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Webp))
        {
            throw new InvalidImageException("Upload a PNG, JPEG or WebP image.");
        }

        SKImageInfo info = codec.Info;
        if (info.Width <= 0 || info.Height <= 0 || (long)info.Width * info.Height > limits.MaxLogoPixels)
        {
            throw new InvalidImageException("The image dimensions are too large.");
        }

        using SKBitmap? decoded = SKBitmap.Decode(codec, new SKImageInfo(info.Width, info.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
        if (decoded is null)
        {
            throw new InvalidImageException("The image could not be read.");
        }

        int longest = Math.Max(decoded.Width, decoded.Height);
        SKBitmap output = decoded;
        SKBitmap? resized = null;
        if (longest > maxEdge)
        {
            double scale = (double)maxEdge / longest;
            var target = new SKImageInfo(
                Math.Max(1, (int)Math.Round(decoded.Width * scale)),
                Math.Max(1, (int)Math.Round(decoded.Height * scale)),
                SKColorType.Rgba8888,
                SKAlphaType.Premul);
            resized = decoded.Resize(target, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
            output = resized ?? throw new InvalidImageException("The image could not be resized.");
        }

        try
        {
            using SKImage image = SKImage.FromBitmap(output);
            using SKData encoded = image.Encode(format, quality);
            if (encoded is null)
            {
                throw new InvalidImageException("The image could not be processed.");
            }

            return new ProcessedImage(encoded.ToArray(), contentType, extension);
        }
        finally
        {
            resized?.Dispose();
        }
    }
}
