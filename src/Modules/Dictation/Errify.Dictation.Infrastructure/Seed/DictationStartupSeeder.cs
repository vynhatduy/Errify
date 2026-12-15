using Errify.Dictation.Application.Abstractions;
using Errify.Dictation.Application.Services;
using Errify.Dictation.Domain.Entities;
using Errify.Dictation.Infrastructure.Persistence;
using Errify.Dictation.Infrastructure.Storage;
using Errify.SharedKernel.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Errify.Dictation.Infrastructure.Seed;

public sealed class DictationStartupSeeder(
    DictationDbContext dbContext,
    IDictationAudioStorage audioStorage,
    IOptions<DictationStorageOptions> storageOptions,
    TimeProvider timeProvider,
    ILogger<DictationStartupSeeder> logger)
{
    private static readonly Guid SystemSeederUserId = Guid.Parse("00000000-0000-0000-0000-000000000001");

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        bool anyPackExists = await dbContext.Packs
            .AsNoTracking()
            .AnyAsync(cancellationToken)
            .ConfigureAwait(false);

        if (anyPackExists)
        {
            return;
        }

        string? zipPath = ResolveSeedZipPath(storageOptions.Value.SeedZipPath);
        if (zipPath is null)
        {
            logger.LogInformation("No dictation seed ZIP found; skipping startup dictation pack seeding.");
            return;
        }

        await using FileStream stream = File.OpenRead(zipPath);
        Result<ParsedDictationPack> parseResult = ZipDictationPackParser.Parse(stream);
        if (parseResult.IsFailure)
        {
            logger.LogWarning(
                "Failed to parse dictation seed ZIP at {Path}: {Code} - {Message}",
                zipPath,
                parseResult.Error.Code,
                parseResult.Error.Message);
            return;
        }

        ParsedDictationPack parsed = parseResult.Value;
        string title = !string.IsNullOrWhiteSpace(parsed.SuggestedTitle)
            ? parsed.SuggestedTitle.Trim()
            : "Bộ bài Nghe & Chép Khởi đầu";
        string level = !string.IsNullOrWhiteSpace(parsed.SuggestedLevel)
            ? parsed.SuggestedLevel.Trim().ToUpperInvariant()
            : "B1";

        DictationPack pack = DictationPack.Create(
            title,
            "Bộ bài luyện nghe & chép chính tả mẫu sẵn sàng để bắt đầu ngay.",
            level,
            SystemSeederUserId,
            timeProvider.GetUtcNow(),
            isPublished: true);

        try
        {
            foreach (ParsedDictationEntry entry in parsed.Entries)
            {
                string storageKey = await audioStorage.SaveAsync(
                    pack.Id,
                    entry.AudioFileName,
                    entry.AudioBytes,
                    cancellationToken).ConfigureAwait(false);

                pack.AddItem(
                    entry.OrderIndex,
                    entry.Title,
                    entry.Transcript,
                    entry.AudioFileName,
                    storageKey,
                    entry.ContentType,
                    entry.AudioBytes.LongLength);
            }

            await dbContext.Packs.AddAsync(pack, cancellationToken).ConfigureAwait(false);
            await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            logger.LogInformation(
                "Seeded default dictation pack '{Title}' ({ItemCount} items) from {Path}.",
                pack.Title,
                pack.Items.Count,
                zipPath);
        }
        catch
        {
            await audioStorage.DeletePackAsync(pack.Id, CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    internal static string? ResolveSeedZipPath(string? configuredPath)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath) && File.Exists(configuredPath))
        {
            return Path.GetFullPath(configuredPath);
        }

        string[] candidates =
        [
            Path.Combine(AppContext.BaseDirectory, "Seed", "default-dictation-pack.zip"),
            Path.Combine(Directory.GetCurrentDirectory(), "seeds", "dictation", "default-dictation-pack.zip"),
            Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "dictation-packs", "errify-dictation-100-samples.zip")
        ];

        foreach (string candidate in candidates)
        {
            if (File.Exists(candidate))
            {
                return Path.GetFullPath(candidate);
            }
        }

        return null;
    }
}
