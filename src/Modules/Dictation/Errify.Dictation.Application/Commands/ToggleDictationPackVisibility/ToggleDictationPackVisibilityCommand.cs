using Errify.Dictation.Application.Abstractions;
using Errify.Dictation.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Dictation.Application.Commands.ToggleDictationPackVisibility;

public sealed record ToggleDictationPackVisibilityCommand(
    Guid PackId,
    bool IsPublished) : IRequest<Result>;

public sealed class ToggleDictationPackVisibilityCommandHandler(
    IDictationRepository repository,
    IDictationUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IRequestHandler<ToggleDictationPackVisibilityCommand, Result>
{
    public async Task<Result> HandleAsync(
        ToggleDictationPackVisibilityCommand request,
        CancellationToken cancellationToken = default)
    {
        DictationPack? pack = await repository.GetPackByIdAsync(request.PackId, cancellationToken);
        if (pack is null)
        {
            return Result.Failure(DictationErrors.PackNotFound);
        }

        pack.SetPublished(request.IsPublished, timeProvider.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
