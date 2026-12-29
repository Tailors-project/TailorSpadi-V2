using Microsoft.Extensions.Options;
using TailorSpadi.Application.Abstractions;
using TailorSpadi.Application.Options;

namespace TailorSpadi.Infrastructure.Storage;

/// <summary>
/// Stores objects on local disk beneath a configured root. Keys are server-generated, but they are still
/// validated so a bad key can never escape the root directory.
/// </summary>
public sealed class LocalFileStorage : IFileStorage
{
    private readonly string _root;

    public LocalFileStorage(IOptions<StorageOptions> options)
    {
        _root = Path.GetFullPath(options.Value.Root);
    }

    public long? BusinessBytes(Guid? tenant, CancellationToken ct)
    {
        long bytes = 0;
        foreach (var area in new[] { "styles", "staff", "logos" })
        {
            var directory = new DirectoryInfo(Path.Combine(_root, area, tenant?.ToString("N") ?? ""));
            if (!directory.Exists)
            {
                continue;
            }
            try
            {
                foreach (var file in directory.EnumerateFiles("*", SearchOption.AllDirectories))
                {
                    ct.ThrowIfCancellationRequested();
                    if (file.Extension != ".tmp")
                    {
                        bytes += file.Length;
                    }
                }
            }
            catch (IOException)
            {
                return null;
            }
        }
        return bytes;
    }

    public async Task SaveAsync(string key, byte[] content, CancellationToken cancellationToken)
    {
        string path = ResolvePath(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        // Write to a temporary file first so a reader never sees a half-written object.
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllBytesAsync(temporary, content, cancellationToken);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    public async Task<byte[]?> ReadAsync(string key, CancellationToken cancellationToken)
    {
        string path = ResolvePath(key);
        return File.Exists(path) ? await File.ReadAllBytesAsync(path, cancellationToken) : null;
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        string path = ResolvePath(key);
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                File.Delete(path);
                return;
            }
            catch (IOException) when (attempt < 2)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken);
            }
        }
    }

    private string ResolvePath(string key)
    {
        bool safeCharacters = key.Length is > 0 and <= 200
            && key.All(character => char.IsAsciiLetterOrDigit(character) || character is '/' or '-' or '_' or '.');
        if (!safeCharacters || key.Contains("..", StringComparison.Ordinal) || key.StartsWith('/'))
        {
            throw new ArgumentException("The storage key is not valid.", nameof(key));
        }

        string full = Path.GetFullPath(Path.Combine(_root, key));
        if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new ArgumentException("The storage key is not valid.", nameof(key));
        }

        return full;
    }
}
