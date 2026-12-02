using Errify.Dictation.Application.Abstractions;
using Errify.Dictation.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Dictation.Application.Commands.DeleteDictationPack;

public sealed record DeleteDictationPackCommand(Guid PackId) : IRequest<Result>;

public sealed class DeleteDictationPackCommandHandler(
    IDictationRepository repository,
    IDictationAudioStorage audioStorage,
    IDictationUnitOfWork unitOfWork) : IRequestHandler<DeleteDictationPackCommand, Result>
{
    public async Task<Result> HandleAsync(
        DeleteDictationPackCommand request,
        CancellationToken cancellationToken = default)
    {
        DictationPack? pack = await repository.GetPackByIdAsync(request.PackId, cancellationToken);
        if (pack is null)
        {
            return Result.Failure(DictationErrors.PackNotFound);
        }

        repository.RemovePack(pack);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await audioStorage.DeletePackAsync(pack.Id, cancellationToken);

        return Result.Success();
    }
}
