namespace TailorSpadi.Application.Abstractions;

/// <summary>Stores binary objects under server-generated keys. Local disk now, cloud storage later.</summary>
public interface IFileStorage
{
    // Providers without a usage meter report an unavailable value, never a misleading zero.
    long? BusinessBytes(Guid? tenant, CancellationToken ct) => null;
    Task SaveAsync(string key, byte[] content, CancellationToken cancellationToken);
    Task<byte[]?> ReadAsync(string key, CancellationToken cancellationToken);
    Task DeleteAsync(string key, CancellationToken cancellationToken);
}
