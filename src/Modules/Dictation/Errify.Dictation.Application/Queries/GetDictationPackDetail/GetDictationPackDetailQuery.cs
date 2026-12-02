using Errify.Dictation.Application.Abstractions;
using Errify.Dictation.Application.Models;
using Errify.Dictation.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Dictation.Application.Queries.GetDictationPackDetail;

public sealed record GetDictationPackDetailQuery(
    Guid PackId,
    Guid? UserId = null,
    bool AllowUnpublished = false) : IRequest<Result<DictationPackDetailDto>>;

public sealed class GetDictationPackDetailQueryHandler(IDictationRepository repository)
    : IRequestHandler<GetDictationPackDetailQuery, Result<DictationPackDetailDto>>
{
    public async Task<Result<DictationPackDetailDto>> HandleAsync(
        GetDictationPackDetailQuery request,
        CancellationToken cancellationToken = default)
    {
        DictationPack? pack = await repository.GetPackByIdAsync(request.PackId, cancellationToken);
        if (pack is null || (!pack.IsPublished && !request.AllowUnpublished))
        {
            return Result.Failure<DictationPackDetailDto>(DictationErrors.PackNotFound);
        }

        List<DictationItem> orderedItems = pack.Items
            .OrderBy(static i => i.OrderIndex)
            .ToList();

        IReadOnlyDictionary<Guid, (int? BestAccuracy, int AttemptCount)> stats =
            request.UserId.HasValue && orderedItems.Count > 0
                ? await repository.GetUserItemStatsAsync(
                    request.UserId.Value,
                    orderedItems.Select(static i => i.Id).ToList(),
                    cancellationToken)
                : new Dictionary<Guid, (int? BestAccuracy, int AttemptCount)>();

        List<DictationItemSummaryDto> itemDtos = orderedItems
            .Select(item =>
            {
                stats.TryGetValue(item.Id, out (int? BestAccuracy, int AttemptCount) stat);
                return new DictationItemSummaryDto(
                    item.Id,
                    item.OrderIndex,
                    item.Title,
                    item.AudioFileName,
                    stat.BestAccuracy,
                    stat.AttemptCount);
            })
            .ToList();

        return Result.Success(new DictationPackDetailDto(
            pack.Id,
            pack.Title,
            pack.Description,
            pack.ContentLevel,
            pack.IsPublished,
            itemDtos));
    }
}
