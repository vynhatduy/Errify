using Errify.Dictation.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace Errify.Dictation.Infrastructure.Storage;

internal sealed class LocalDictationAudioStorage(IOptions<DictationStorageOptions> options) : IDictationAudioStorage
{
    private string RootDirectory => string.IsNullOrWhiteSpace(options.Value.RootPath)
        ? Path.Combine(AppContext.BaseDirectory, "App_Data", "dictation-audio")
        : Path.GetFullPath(options.Value.RootPath);

    public async Task<string> SaveAsync(
        Guid packId,
        string fileName,
        byte[] audioBytes,
        CancellationToken cancellationToken = default)
    {
        string ext = Path.GetExtension(fileName);
        string safeExt = string.IsNullOrWhiteSpace(ext) ? ".mp3" : ext.ToLowerInvariant();
        string storageKey = $"{packId:N}/{Guid.NewGuid():N}{safeExt}";

        string fullPath = ResolveSafePath(storageKey);
        string? parentDir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrWhiteSpace(parentDir))
        {
            Directory.CreateDirectory(parentDir);
        }

        await File.WriteAllBytesAsync(fullPath, audioBytes, cancellationToken);
        return storageKey;
    }

    public Task<Stream?> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(storageKey))
        {
            return Task.FromResult<Stream?>(null);
        }

        string fullPath = ResolveSafePath(storageKey);
        if (!File.Exists(fullPath))
        {
            return Task.FromResult<Stream?>(null);
        }

        Stream stream = new FileStream(
            fullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 64 * 1024,
            useAsync: true);

        return Task.FromResult<Stream?>(stream);
    }

    public Task DeletePackAsync(Guid packId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        string packDir = ResolveSafePath(packId.ToString("N"));
        if (Directory.Exists(packDir))
        {
            Directory.Delete(packDir, recursive: true);
        }

        return Task.CompletedTask;
    }

    private string ResolveSafePath(string relativeKey)
    {
        string root = Path.GetFullPath(RootDirectory);
        string rootWithSeparator = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;
        string normalizedRelative = relativeKey.Replace('/', Path.DirectorySeparatorChar);
        string combined = Path.GetFullPath(Path.Combine(root, normalizedRelative));

        if (!combined.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Invalid dictation storage key.");
        }

        return combined;
    }
}
