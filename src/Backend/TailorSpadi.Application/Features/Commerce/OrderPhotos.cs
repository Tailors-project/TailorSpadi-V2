using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Common;

namespace TailorSpadi.Application.Features.Commerce;

internal static class OrderPhotos
{
    public static string[] Read(IImageProcessor images, string[]? photos, string[]? previous = null)
    {
        if (photos is { Length: > 3 })
        {
            throw ProblemException.BadRequest("invalid_photo", "Attach up to three photos.");
        }

        return (photos ?? []).Select(photo => Photo(images, photo, previous)).ToArray();
    }

    private static string Photo(IImageProcessor images, string? photo, string[]? previous)
    {
        if (!string.IsNullOrEmpty(photo) && photo.Length <= 1_500_000)
        {
            if (previous?.Contains(photo) == true)
            {
                return photo;
            }

            try
            {
                var bytes = Convert.FromBase64String(photo[(photo.IndexOf(',') + 1)..]);
                if (bytes.Length > 1_000_000)
                {
                    throw new InvalidImageException("Image is too large.");
                }

                var image = images.ProcessFabricPhoto(bytes);
                if (image.Content.Length <= 250_000)
                {
                    return $"data:{image.ContentType};base64,{Convert.ToBase64String(image.Content)}";
                }
            }
            catch (Exception ex) when (ex is FormatException or InvalidImageException)
            {
                // Return the same safe message for corrupt and unsupported uploads.
            }
        }

        throw ProblemException.BadRequest("invalid_photo", "Choose a smaller JPEG, PNG or WebP photo (up to 1 MB).");
    }
}
