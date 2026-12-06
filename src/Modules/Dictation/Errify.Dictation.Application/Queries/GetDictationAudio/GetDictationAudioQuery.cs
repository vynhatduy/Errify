using Errify.Dictation.Application.Abstractions;
using Errify.Dictation.Application.Models;
using Errify.Dictation.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Dictation.Application.Queries.GetDictationAudio;

public sealed record GetDictationAudioQuery(
    Guid ItemId,
    bool AllowUnpublished = false) : IRequest<Result<DictationAudioFileDto>>;

public sealed class GetDictationAudioQueryHandler(
    IDictationRepository repository,
    IDictationAudioStorage audioStorage) : IRequestHandler<GetDictationAudioQuery, Result<DictationAudioFileDto>>
{
    public async Task<Result<DictationAudioFileDto>> HandleAsync(
        GetDictationAudioQuery request,
        CancellationToken cancellationToken = default)
    {
        DictationItem? item = await repository.GetItemByIdAsync(request.ItemId, cancellationToken);
        if (item is null)
        {
            return Result.Failure<DictationAudioFileDto>(DictationErrors.ItemNotFound);
        }

        if (!request.AllowUnpublished)
        {
            DictationPack? pack = await repository.GetPackByIdAsync(item.PackId, cancellationToken);
            if (pack is not null && !pack.IsPublished)
            {
                return Result.Failure<DictationAudioFileDto>(DictationErrors.ItemNotFound);
            }
        }

        Stream? stream = await audioStorage.OpenReadAsync(item.AudioStorageKey, cancellationToken);
        if (stream is null)
        {
            return Result.Failure<DictationAudioFileDto>(DictationErrors.AudioFileMissing);
        }

        return Result.Success(new DictationAudioFileDto(
            stream,
            item.ContentType,
            item.AudioFileName));
    }
}
