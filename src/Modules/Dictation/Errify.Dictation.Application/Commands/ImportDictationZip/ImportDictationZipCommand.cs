using Errify.Dictation.Application.Abstractions;
using Errify.Dictation.Application.Models;
using Errify.Dictation.Application.Services;
using Errify.Dictation.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Dictation.Application.Commands.ImportDictationZip;

public sealed record ImportDictationZipCommand(
    Stream ZipStream,
    string? Title,
    string? Description,
    string? ContentLevel,
    Guid AdminUserId,
    bool IsPublished = true) : IRequest<Result<ImportDictationZipResultDto>>;

public sealed class ImportDictationZipCommandHandler(
    IDictationRepository repository,
    IDictationAudioStorage audioStorage,
    IDictationUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IRequestHandler<ImportDictationZipCommand, Result<ImportDictationZipResultDto>>
{
    public async Task<Result<ImportDictationZipResultDto>> HandleAsync(
        ImportDictationZipCommand request,
        CancellationToken cancellationToken = default)
    {
        Result<ParsedDictationPack> parseResult = ZipDictationPackParser.Parse(request.ZipStream);
        if (parseResult.IsFailure)
        {
            return Result.Failure<ImportDictationZipResultDto>(parseResult.Error);
        }

        ParsedDictationPack parsed = parseResult.Value;
        string effectiveTitle = !string.IsNullOrWhiteSpace(request.Title)
            ? request.Title.Trim()
            : (!string.IsNullOrWhiteSpace(parsed.SuggestedTitle) ? parsed.SuggestedTitle.Trim() : string.Empty);

        if (string.IsNullOrWhiteSpace(effectiveTitle))
        {
            return Result.Failure<ImportDictationZipResultDto>(DictationErrors.InvalidTitle);
        }

        string effectiveLevel = !string.IsNullOrWhiteSpace(request.ContentLevel)
            ? request.ContentLevel.Trim().ToUpperInvariant()
            : (!string.IsNullOrWhiteSpace(parsed.SuggestedLevel) ? parsed.SuggestedLevel.Trim().ToUpperInvariant() : "B1");

        DictationPack pack = DictationPack.Create(
            effectiveTitle,
            request.Description,
            effectiveLevel,
            request.AdminUserId,
            timeProvider.GetUtcNow(),
            request.IsPublished);

        try
        {
            foreach (ParsedDictationEntry entry in parsed.Entries)
            {
                string storageKey = await audioStorage.SaveAsync(
                    pack.Id,
                    entry.AudioFileName,
                    entry.AudioBytes,
                    cancellationToken);

                pack.AddItem(
                    entry.OrderIndex,
                    entry.Title,
                    entry.Transcript,
                    entry.AudioFileName,
                    storageKey,
                    entry.ContentType,
                    entry.AudioBytes.LongLength);
            }

            await repository.AddPackAsync(pack, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await audioStorage.DeletePackAsync(pack.Id, CancellationToken.None);
            throw;
        }

        return Result.Success(new ImportDictationZipResultDto(
            pack.Id,
            pack.Title,
            pack.ContentLevel,
            pack.Items.Count));
    }
}
