using Errify.ErrorAnalysis.Application.Abstractions;
using Errify.ErrorAnalysis.Domain.Entities;
using Errify.Learning.Contracts;
using Errify.SharedKernel.Messaging;

namespace Errify.ErrorAnalysis.Application.IntegrationEvents;

public sealed class QuestionFailedIntegrationEventHandler
    : INotificationHandler<QuestionFailedIntegrationEvent>
{
    private readonly IUserErrorRecordRepository _repository;
    private readonly IErrorAnalysisUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public QuestionFailedIntegrationEventHandler(
        IUserErrorRecordRepository repository,
        IErrorAnalysisUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task HandleAsync(
        QuestionFailedIntegrationEvent notification,
        CancellationToken cancellationToken = default)
    {
        if (notification.ErrorPatternCodes.Count == 0)
        {
            return;
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();

        foreach (string rawCode in notification.ErrorPatternCodes.Distinct(StringComparer.Ordinal))
        {
            UserErrorRecord? existing = await _repository
                .FindByUserAndPatternAsync(notification.UserId, rawCode, cancellationToken)
                .ConfigureAwait(false);

            if (existing is not null)
            {
                existing.RecordFailure(now);
                continue;
            }

            var created = UserErrorRecord.Create(Guid.NewGuid(), notification.UserId, rawCode, now);
            await _repository.AddAsync(created, cancellationToken).ConfigureAwait(false);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
