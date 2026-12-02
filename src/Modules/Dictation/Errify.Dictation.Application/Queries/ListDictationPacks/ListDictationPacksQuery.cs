using Errify.Dictation.Application.Abstractions;
using Errify.Dictation.Application.Models;
using Errify.Dictation.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Dictation.Application.Queries.ListDictationPacks;

public sealed record ListDictationPacksQuery(bool IncludeUnpublished = false)
    : IRequest<Result<IReadOnlyList<DictationPackListItemDto>>>;

public sealed class ListDictationPacksQueryHandler(IDictationRepository repository)
    : IRequestHandler<ListDictationPacksQuery, Result<IReadOnlyList<DictationPackListItemDto>>>
{
    public async Task<Result<IReadOnlyList<DictationPackListItemDto>>> HandleAsync(
        ListDictationPacksQuery request,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<DictationPack> packs = request.IncludeUnpublished
            ? await repository.ListAllPacksAsync(cancellationToken)
            : await repository.ListPublishedPacksAsync(cancellationToken);

        IReadOnlyList<DictationPackListItemDto> result = packs
            .Select(static p => new DictationPackListItemDto(
                p.Id,
                p.Title,
                p.Description,
                p.ContentLevel,
                p.IsPublished,
                p.Items.Count,
                p.CreatedAtUtc))
            .ToList();

        return Result.Success(result);
    }
}
